import json
from unittest.mock import MagicMock

from consumers.document_consumer import DocumentConsumer


def make_consumer():
    # Bypass __init__: no RabbitMQ, MinIO, Qdrant or model loading
    consumer = DocumentConsumer.__new__(DocumentConsumer)
    consumer.executor = MagicMock()
    consumer.ai_service = MagicMock()
    consumer.qdrant_service = MagicMock()
    return consumer


def test_callback_passes_file_name_to_the_worker_task():
    consumer = make_consumer()
    body = json.dumps({"message": {
        "document_id": "d1", "chat_id": "c1", "file_path": "c1/abc.pdf", "file_name": "report.pdf",
    }}).encode()

    consumer.callback(MagicMock(), MagicMock(delivery_tag=7), None, body)

    args = consumer.executor.submit.call_args.args
    assert "report.pdf" in args


def test_process_document_stores_chunks_with_document_name(tmp_path):
    consumer = make_consumer()
    pdf = tmp_path / "doc.pdf"
    pdf.write_bytes(b"%PDF" + b"0" * 200)
    chunks = [{"index": 0, "page": 1, "text": "hello"}]
    consumer.ai_service.extract_pages_from_pdf.return_value = ["hello"]
    consumer.ai_service.chunk_pages.return_value = chunks
    consumer.ai_service.generate_embeddings.return_value = chunks

    assert consumer.process_document("d1", str(pdf), "c1", file_name="report.pdf") is True

    consumer.ai_service.chunk_pages.assert_called_once_with(["hello"])
    consumer.qdrant_service.store_document_chunks.assert_called_once_with(
        collection_name="chat_c1", document_id="d1", chunks=chunks, document_name="report.pdf"
    )
