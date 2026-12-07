from unittest.mock import MagicMock

from services.answer_service import NO_INFO_ANSWER, build_answer
from services.llm_service import LLMError

CHUNKS = [
    {"text": "Revenue grew 10% in 2025.", "score": 0.82, "document_name": "report.pdf", "page": 3},
    {"text": "Costs were flat.", "score": 0.71},
]


def test_low_score_returns_no_info_without_calling_llm():
    llm = MagicMock()
    chunks = [{"text": "unrelated", "score": 0.3}]

    answer = build_answer("q", chunks, llm, relevance_threshold=0.5)

    assert answer == NO_INFO_ANSWER
    llm.generate.assert_not_called()


def test_no_chunks_returns_no_info_without_calling_llm():
    llm = MagicMock()

    answer = build_answer("q", [], llm)

    assert answer == NO_INFO_ANSWER
    llm.generate.assert_not_called()


def test_llm_success_returns_answer_with_source_list():
    llm = MagicMock()
    llm.generate.return_value = "Revenue grew by 10% [1]."

    answer = build_answer("How did revenue change?", CHUNKS, llm, relevance_threshold=0.5)

    assert answer.startswith("Revenue grew by 10% [1].")
    assert "Sources:" in answer
    assert "[1] report.pdf, p. 3" in answer
    assert '[2] "Costs were flat."' in answer
    llm.generate.assert_called_once()


def test_llm_error_falls_back_to_raw_chunks():
    llm = MagicMock()
    llm.generate.side_effect = LLMError("timeout")

    answer = build_answer("q", CHUNKS, llm, relevance_threshold=0.5)

    assert answer.startswith("Could not generate an answer. The relevant sections are:")
    assert "[Match 1 - Score: 0.82]\nRevenue grew 10% in 2025." in answer
    assert "[Match 2 - Score: 0.71]\nCosts were flat." in answer


def test_llm_disabled_returns_raw_chunks_without_calling_llm():
    llm = MagicMock()

    answer = build_answer("q", CHUNKS, llm, llm_enabled=False, relevance_threshold=0.5)

    assert answer == (
        "[Match 1 - Score: 0.82]\nRevenue grew 10% in 2025.\n\n"
        "[Match 2 - Score: 0.71]\nCosts were flat.\n"
    )
    llm.generate.assert_not_called()
