from unittest.mock import MagicMock, patch

import pytest
import requests

from services.llm_service import LLMError, OllamaClient, build_messages


def make_client():
    return OllamaClient(base_url="http://ollama:11434", model="test-model", timeout_seconds=30)


def ok_response(body):
    response = MagicMock()
    response.status_code = 200
    response.json.return_value = body
    return response


def test_build_messages_numbers_sources_and_includes_question_and_rules():
    chunks = [
        {"text": "Revenue grew 10%.", "document_name": "report.pdf", "page": 3},
        {"text": "Costs were flat."},
    ]

    messages = build_messages("How did revenue change?", chunks)

    assert [m["role"] for m in messages] == ["system", "user"]
    system, user = messages[0]["content"], messages[1]["content"]
    assert "do not make anything up" in system.lower()
    assert "[1] (report.pdf, p. 3) Revenue grew 10%." in user
    assert "[2] Costs were flat." in user
    assert user.rstrip().endswith("Question: How did revenue change?")


def test_build_messages_works_without_document_name_or_page():
    chunks = [{"text": "only text"}, {"text": "named", "document_name": "a.pdf"}, {"text": "paged", "page": 7}]

    user = build_messages("q", chunks)[1]["content"]

    assert "[1] only text" in user
    assert "[2] (a.pdf) named" in user
    assert "[3] (p. 7) paged" in user


@patch("services.llm_service.requests.post")
def test_generate_returns_message_content_and_sends_expected_request(mock_post):
    mock_post.return_value = ok_response({"message": {"role": "assistant", "content": "The answer [1]"}})
    messages = [{"role": "user", "content": "hi"}]

    answer = make_client().generate(messages)

    assert answer == "The answer [1]"
    url = mock_post.call_args.args[0]
    body = mock_post.call_args.kwargs["json"]
    assert url == "http://ollama:11434/api/chat"
    assert body["model"] == "test-model"
    assert body["messages"] == messages
    assert body["stream"] is False
    assert body["options"]["num_ctx"] == 4096
    assert mock_post.call_args.kwargs["timeout"] == (5, 30)


@patch("services.llm_service.requests.post", side_effect=requests.Timeout("read timed out"))
def test_generate_raises_llm_error_on_timeout(mock_post):
    with pytest.raises(LLMError):
        make_client().generate([{"role": "user", "content": "hi"}])


@patch("services.llm_service.requests.post")
def test_generate_raises_llm_error_on_server_error(mock_post):
    response = MagicMock()
    response.status_code = 500
    response.text = "model crashed"
    mock_post.return_value = response

    with pytest.raises(LLMError):
        make_client().generate([{"role": "user", "content": "hi"}])


@patch("services.llm_service.requests.post")
def test_generate_raises_llm_error_on_unexpected_json(mock_post):
    mock_post.return_value = ok_response({"error": "something else"})

    with pytest.raises(LLMError):
        make_client().generate([{"role": "user", "content": "hi"}])
