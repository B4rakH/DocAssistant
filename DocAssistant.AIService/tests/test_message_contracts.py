from contracts.message_contracts import DocumentUploadedEvent

MESSAGE = {"document_id": "d1", "chat_id": "c1", "file_path": "c1/abc.pdf"}


def test_document_uploaded_event_reads_file_name():
    event = DocumentUploadedEvent.from_message({**MESSAGE, "file_name": "report.pdf"})

    assert event.file_name == "report.pdf"


def test_document_uploaded_event_without_file_name_still_parses():
    event = DocumentUploadedEvent.from_message(MESSAGE)

    assert event.file_name is None
