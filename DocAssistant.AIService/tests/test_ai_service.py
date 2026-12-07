from unittest.mock import MagicMock, patch

import pytest

from services.ai_service import AIService


@pytest.fixture
def service():
    # Skip loading the real embedding model
    with patch.object(AIService, "_load_embedding_model"):
        return AIService("unused")


def fake_pdf(page_texts):
    pdf = MagicMock()
    pdf.pages = [MagicMock(**{"extract_text.return_value": text}) for text in page_texts]
    pdf.__enter__.return_value = pdf
    return pdf


def pdf_file(tmp_path):
    path = tmp_path / "doc.pdf"
    path.write_bytes(b"%PDF")
    return str(path)


def test_extract_pages_keeps_empty_pages_so_page_numbers_stay_right(service, tmp_path):
    with patch("services.ai_service.pdfplumber.open", return_value=fake_pdf(["first", None, "third"])):
        pages = service.extract_pages_from_pdf(pdf_file(tmp_path))

    assert pages == ["first", "", "third"]


def test_extract_pages_raises_when_pdf_has_no_text(service, tmp_path):
    reader = MagicMock(pages=[MagicMock(**{"extract_text.return_value": ""})])
    with patch("services.ai_service.pdfplumber.open", return_value=fake_pdf([None])), \
            patch("services.ai_service.PdfReader", return_value=reader):
        with pytest.raises(Exception, match="no text found"):
            service.extract_pages_from_pdf(pdf_file(tmp_path))


def test_chunk_pages_sets_page_numbers_and_indexes_across_the_document(service):
    service.chunk_size = 10
    service.chunk_overlap = 2

    chunks = service.chunk_pages(["a" * 15, "", "b" * 5])

    assert [c["page"] for c in chunks] == [1, 1, 3]
    assert [c["index"] for c in chunks] == [0, 1, 2]
    assert [c["text"] for c in chunks] == ["a" * 10, "a" * 7, "b" * 5]
