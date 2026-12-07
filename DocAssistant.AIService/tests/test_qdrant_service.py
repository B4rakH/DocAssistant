import uuid

from qdrant_client import QdrantClient
from qdrant_client.models import PointStruct

from services.qdrant_service import QdrantService

COLLECTION = "chat_x"


def chunk(index, text, vector):
    return {
        "index": index,
        "text": text,
        "start_pos": 0,
        "end_pos": len(text),
        "length": len(text),
        "embedding": vector,
    }


def make_service():
    service = QdrantService(client=QdrantClient(":memory:"))
    service.create_collection(COLLECTION, vector_size=3)
    return service


def test_search_similar_chunks_returns_closest_chunk_first():
    service = make_service()
    service.store_document_chunks(COLLECTION, "doc-1", [
        chunk(0, "alpha", [1, 0, 0]),
        chunk(1, "beta", [0, 1, 0]),
    ])

    results = service.search_similar_chunks(COLLECTION, [0.9, 0.1, 0.0], limit=2)

    assert [r["text"] for r in results] == ["alpha", "beta"]
    assert results[0]["score"] > results[1]["score"]
    assert results[0]["document_id"] == "doc-1"


def test_search_similar_chunks_filters_by_document_id():
    service = make_service()
    service.store_document_chunks(COLLECTION, "doc-1", [chunk(0, "alpha", [1, 0, 0])])
    service.store_document_chunks(COLLECTION, "doc-2", [chunk(0, "gamma", [1, 0, 0])])

    results = service.search_similar_chunks(COLLECTION, [1, 0, 0], limit=5, document_id="doc-2")

    assert [r["text"] for r in results] == ["gamma"]


def test_get_collection_info_reports_point_count():
    service = make_service()
    service.store_document_chunks(COLLECTION, "doc-1", [
        chunk(0, "alpha", [1, 0, 0]),
        chunk(1, "beta", [0, 1, 0]),
    ])

    info = service.get_collection_info(COLLECTION)

    assert info["points_count"] == 2
    assert "indexed_vectors_count" in info
    assert "vectors_count" not in info


def test_search_returns_document_name_and_page():
    service = make_service()
    stored = chunk(0, "alpha", [1, 0, 0])
    stored["page"] = 3
    service.store_document_chunks(COLLECTION, "doc-1", [stored], document_name="report.pdf")

    result = service.search_similar_chunks(COLLECTION, [1, 0, 0], limit=1)[0]

    assert result["document_name"] == "report.pdf"
    assert result["page"] == 3


def test_search_tolerates_chunks_stored_before_name_and_page_existed():
    service = make_service()
    service.client.upsert(COLLECTION, points=[
        PointStruct(id=str(uuid.uuid4()), vector=[1, 0, 0],
                    payload={"document_id": "old", "chunk_index": 0, "text": "old chunk"}),
    ])

    result = service.search_similar_chunks(COLLECTION, [1, 0, 0], limit=1)[0]

    assert result["text"] == "old chunk"
    assert result["document_name"] is None
    assert result["page"] is None
