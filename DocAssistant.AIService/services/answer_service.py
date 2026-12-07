"""
Answer Service
Turns the retrieved chunks for a question into the text sent back to the Gateway.
"""

import logging
from typing import Dict, List

from services.llm_service import LLMError, build_messages, source_label

logger = logging.getLogger(__name__)

NO_INFO_ANSWER = "I couldn't find any information about this question in the uploaded documents."
FALLBACK_HEADER = "Could not generate an answer. The relevant sections are:"
EXCERPT_LENGTH = 80


def format_raw_chunks(chunks: List[Dict]) -> str:
    """The answer format used before the LLM: the chunks themselves, with their scores."""
    parts = []
    for i, chunk in enumerate(chunks, 1):
        score = chunk.get('score', 0)
        text = chunk.get('text', '')
        parts.append(f"[Match {i} - Score: {score:.2f}]\n{text}\n")
    return "\n".join(parts)


def format_sources(chunks: List[Dict]) -> str:
    """Source list for the [n] citations: document and page if known, otherwise a short excerpt."""
    lines = ["Sources:"]
    for i, chunk in enumerate(chunks, 1):
        label = source_label(chunk)
        if not label:
            text = " ".join(chunk.get('text', '').split())
            if len(text) > EXCERPT_LENGTH:
                text = text[:EXCERPT_LENGTH].rstrip() + "..."
            label = f'"{text}"'
        lines.append(f"[{i}] {label}")
    return "\n".join(lines)


def build_answer(question: str, chunks: List[Dict], llm_client,
                 llm_enabled: bool = True, relevance_threshold: float = 0.5) -> str:
    """
    1. No chunks, or the best one scores below the threshold: say nothing was found (no LLM call).
    2. LLM disabled: return the raw chunks.
    3. Otherwise ask the LLM; on LLMError fall back to the raw chunks.
    """
    if not chunks or max(chunk.get('score', 0) for chunk in chunks) < relevance_threshold:
        logger.info("   No chunk above the relevance threshold, skipping LLM")
        return NO_INFO_ANSWER

    if not llm_enabled:
        return format_raw_chunks(chunks)

    try:
        logger.info("   Generating answer with LLM...")
        answer = llm_client.generate(build_messages(question, chunks))
    except LLMError as e:
        logger.error(f"   LLM failed, returning raw chunks instead: {e}")
        return f"{FALLBACK_HEADER}\n\n{format_raw_chunks(chunks)}"

    return f"{answer.strip()}\n\n{format_sources(chunks)}"
