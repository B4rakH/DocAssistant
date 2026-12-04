import json
import re
from datetime import datetime, timedelta

from consumers.rabbitmq import encode_message
from contracts.message_contracts import (
    ChatMessageResponseEvent,
    DocumentProcessedEvent,
    utc_now_iso,
)


def test_encode_message_produces_flat_event_json():
    event = DocumentProcessedEvent(document_id="d1", success=True)

    assert json.loads(encode_message(event.to_dict())) == {
        "document_id": "d1",
        "success": True,
        "error_message": None,
        "correlation_id": None,
    }


def test_chat_response_timestamp_is_utc_with_z_suffix():
    event = ChatMessageResponseEvent(chat_id="c", message_id="m", response="r")

    assert re.fullmatch(r"\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{3}Z", event.timestamp)


def test_utc_now_iso_parses_as_utc():
    assert datetime.fromisoformat(utc_now_iso()).utcoffset() == timedelta(0)
