from unittest.mock import Mock

from consumers.rabbitmq import RabbitMQConnection


def test_queues_declared_durable_without_ttl():
    connection = RabbitMQConnection.__new__(RabbitMQConnection)  # skip connecting
    connection.channel = Mock()

    connection._setup_infrastructure()

    declared = {c.kwargs["queue"]: c.kwargs for c in connection.channel.queue_declare.call_args_list}
    assert set(declared) == {
        "documents.uploaded",
        "documents.results",
        "chat.messages.sent",
        "chat.messages.responses",
        "chat.deleted",
    }
    for kwargs in declared.values():
        assert kwargs["durable"] is True
        assert not kwargs.get("arguments")
