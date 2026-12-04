# Critical Bug Fixes (TODO §1) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make the end-to-end flow (create chat → upload PDF → document `Completed` → ask question → answer saved and pushed over SignalR) work, by fixing TODO.md items 1.1–1.8.

**Architecture:** Fixes land on both sides of the RabbitMQ boundary. The Python AI Service gets the Qdrant `query_points` API, flat JSON replies with UTC `Z` timestamps, and TTL-free queue declarations. The .NET Gateway gets an enum-typed `MessageRole`, reply de-duplication through a unique `ReplyToMessageId`, response DTOs for the chat endpoints, and migrations committed to git.

**Tech Stack:** .NET 8 / ASP.NET Core, EF Core 9.0.11 + Npgsql, MassTransit 8.5.7 (RabbitMQ), xUnit 2.5.3 + Moq 4.20.72; Python 3.13, pika 1.3.2, qdrant-client 1.16.2, pytest.

**Spec:** [TODO.md](../../../TODO.md), section "1. 🔴 Kritik hatalar" (items 1.1–1.8, written in Turkish). Item 1.8 points to 3.1 for the DTO shape.

## Global Constraints

- Gateway and tests stay on `net8.0`. Every new EF Core package is pinned to `9.0.11` (the .NET 10 upgrade is 3.15, out of scope).
- Python dependency pins in `requirements.txt` do not change (the 4.13 clean-up is out of scope). Test-only dependencies go in a new `requirements-dev.txt`.
- Python commands run from `DocAssistant.AIService/` with the existing venv: `.venv/Scripts/python`.
- Wire field names stay snake_case and match `contracts/*.schema.json`. No field is added to or removed from any event.
- Gateway → AI Service stays a MassTransit envelope (Python keeps reading `envelope["message"]`). AI Service → Gateway becomes **flat JSON**, the event dict itself, with `content_type='application/json'`.
- Timestamps the AI Service puts on the wire are ISO-8601 UTC ending in `Z`.
- `MessageRole` is persisted as an integer, `User = 0` and `Assistant = 1`, which matches the existing `integer` column. No rows exist to preserve, because saving any message failed before this fix.
- Out of scope: everything outside §1, including DLQ (4.9), Outbox (3.4), error middleware (3.2), and per-chat collections (4.2).
- Commits use `fix(gateway): …` / `fix(ai-service): …` / `test(...)` / `chore(...)`. No AI attribution lines (no `Co-Authored-By`) — user requirement.
- Keep every change clean, simple and minimal — user requirement.

## Review Focus

1. **RabbitMQ queues that already exist with `x-message-ttl`.** Once Task 3 lands, the AI Service declares the queues without that argument, so RabbitMQ answers `PRECONDITION_FAILED` at startup until the old queues are deleted. The expected behaviour is a documented one-time reset (README, Task 7), which Task 8 runs.
2. **The same AI response delivered twice.** This happens on a MassTransit retry or after a reconnect redelivery. The expected result is exactly one assistant row, no second SignalR push, and no exception. Task 4 tests the repository and the consumer for this.
3. **An AI response for a chat deleted in the meantime.** The expected behaviour is to log it and acknowledge the message, with no retry loop that ends in `_error`. Task 4 covers this with `ChatNotFound`.
4. **A response timestamp without `Z`,** for example from an older AI Service build or a `DateTimeKind.Unspecified` value. The expected result is that the row is still saved with a UTC timestamp, because the Gateway stamps the time itself. A Task 4 consumer test covers this.
5. **`GET /api/chats/{id}` for a chat with no messages, or with messages inserted out of order.** The expected result is `messages: []`, never `null`, with messages in ascending `Timestamp` order. Task 5 mapper tests cover this.

---

### Task 1: Qdrant search uses `query_points` (TODO 1.1)

**Files:**
- Create: `DocAssistant.AIService/requirements-dev.txt`, `DocAssistant.AIService/pytest.ini`, `DocAssistant.AIService/tests/__init__.py` (empty)
- Modify: `DocAssistant.AIService/services/qdrant_service.py`
- Test: `DocAssistant.AIService/tests/test_qdrant_service.py`

**Interfaces:**
- Produces: `QdrantService(host: str = "localhost", port: int = 6333, client: QdrantClient | None = None)`. When `client` is given, it is used as is and `_connect()` is skipped. `search_similar_chunks(...)` returns `List[Dict]` with the same keys as today (`id, score, document_id, chunk_index, text, start_pos, end_pos`). `get_collection_info(name)` returns `{'name', 'points_count', 'indexed_vectors_count', 'status'}`.
- Also produces the Python test setup that Tasks 2 and 3 use.

- [ ] **Step 1: Set up pytest**

`requirements-dev.txt` contains `-r requirements.txt` and `pytest>=8`. `pytest.ini` contains:
```ini
[pytest]
testpaths = tests
pythonpath = .
```
Run: `.venv/Scripts/python -m pip install "pytest>=8"`
Expected: pytest installs, and `.venv/Scripts/python -m pytest --version` prints a version.

- [ ] **Step 2: Write the failing tests** in `tests/test_qdrant_service.py`

They use `QdrantService(client=QdrantClient(":memory:"))`, a collection with `vector_size=3`, and a helper `chunk(index, text, vector)` that returns `{'index', 'text', 'start_pos': 0, 'end_pos': len(text), 'length': len(text), 'embedding': vector}`.

```python
def test_search_similar_chunks_returns_closest_chunk_first():
    # store "alpha"=[1,0,0], "beta"=[0,1,0] for document "doc-1" in "chat_x"
    results = svc.search_similar_chunks("chat_x", [0.9, 0.1, 0.0], limit=2)
    assert [r["text"] for r in results] == ["alpha", "beta"]
    assert results[0]["score"] > results[1]["score"]
    assert results[0]["document_id"] == "doc-1"

def test_search_similar_chunks_filters_by_document_id():
    # store "alpha" for "doc-1" and "gamma"=[1,0,0] for "doc-2"
    results = svc.search_similar_chunks("chat_x", [1, 0, 0], limit=5, document_id="doc-2")
    assert [r["text"] for r in results] == ["gamma"]

def test_get_collection_info_reports_point_count():
    # store 2 chunks
    info = svc.get_collection_info("chat_x")
    assert info["points_count"] == 2
    assert "indexed_vectors_count" in info and "vectors_count" not in info
```

- [ ] **Step 3: Run the tests to verify they fail**

Run: `.venv/Scripts/python -m pytest tests/test_qdrant_service.py -v`
Expected: FAIL. The constructor rejects `client` (TypeError); once that is added, the search fails with `AttributeError: ... has no attribute 'search'`.

- [ ] **Step 4: Implement the changes in `services/qdrant_service.py`**

Add the `client` constructor parameter. In `search_similar_chunks`, replace `self.client.search(...)` with `self.client.query_points(collection_name=..., query=query_vector, query_filter=search_filter, limit=limit).points`. In `get_collection_info`, replace `info.vectors_count` with `info.indexed_vectors_count` and rename the key to match.

- [ ] **Step 5: Run the tests to verify they pass**

Run: `.venv/Scripts/python -m pytest -v`
Expected: 3 passed.

- [ ] **Step 6: Commit**

```bash
git add DocAssistant.AIService/requirements-dev.txt DocAssistant.AIService/pytest.ini DocAssistant.AIService/tests DocAssistant.AIService/services/qdrant_service.py
git commit -m "fix(ai-service): use Qdrant query_points API for similarity search"
```

---

### Task 2: AI Service publishes flat JSON with UTC `Z` timestamps (TODO 1.3, 1.5)

**Files:**
- Modify: `DocAssistant.AIService/consumers/rabbitmq.py`, `DocAssistant.AIService/contracts/message_contracts.py`
- Test: `DocAssistant.AIService/tests/test_message_encoding.py`

**Interfaces:**
- Produces: `encode_message(message: dict) -> str`, a module-level function in `consumers/rabbitmq.py` that returns `json.dumps(message)` with no envelope. `RabbitMQConnection.publish_message(routing_key, message)` publishes `encode_message(message)`, keeping `delivery_mode=2` and `content_type='application/json'`.
- Produces: `utc_now_iso() -> str` in `contracts/message_contracts.py`, an ISO-8601 UTC time with millisecond precision ending in `Z`. It becomes the `ChatMessageResponseEvent.timestamp` default factory.
- Why the format matters: the Gateway's `UseRawJsonDeserializer()` deserializes the whole body as the event. The old `{messageId, message, sentTime}` envelope therefore produced `Guid.Empty` ids. Without `Z`, System.Text.Json returns `DateTimeKind.Unspecified`, and Npgsql refuses to write that to `timestamptz`.

- [ ] **Step 1: Write the failing tests**

```python
def test_encode_message_produces_flat_event_json():
    event = DocumentProcessedEvent(document_id="d1", success=True)
    assert json.loads(encode_message(event.to_dict())) == {
        "document_id": "d1", "success": True, "error_message": None, "correlation_id": None}

def test_chat_response_timestamp_is_utc_with_z_suffix():
    evt = ChatMessageResponseEvent(chat_id="c", message_id="m", response="r")
    assert re.fullmatch(r"\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{3}Z", evt.timestamp)

def test_utc_now_iso_parses_as_utc():
    assert datetime.fromisoformat(utc_now_iso()).utcoffset() == timedelta(0)
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `.venv/Scripts/python -m pytest tests/test_message_encoding.py -v`
Expected: FAIL with `ImportError` for `encode_message` and `utc_now_iso`.

- [ ] **Step 3: Implement `encode_message` and `utc_now_iso`, and route `publish_message` through `encode_message`**

`utc_now_iso`: `datetime.now(timezone.utc).isoformat(timespec="milliseconds").replace("+00:00", "Z")`. Delete the envelope construction, and the `uuid` and `datetime` imports in `rabbitmq.py` if they are no longer used. Leave the inbound parsing in `document_consumer.py` unchanged.

- [ ] **Step 4: Run the tests to verify they pass**

Run: `.venv/Scripts/python -m pytest -v`
Expected: all pass (6).

- [ ] **Step 5: Commit**

```bash
git add DocAssistant.AIService/consumers/rabbitmq.py DocAssistant.AIService/contracts/message_contracts.py DocAssistant.AIService/tests/test_message_encoding.py
git commit -m "fix(ai-service): publish flat JSON with UTC timestamps for MassTransit raw deserializer"
```

---

### Task 3: Queue declarations match MassTransit (TODO 1.4)

**Files:**
- Modify: `DocAssistant.AIService/consumers/rabbitmq.py` (`_setup_infrastructure`)
- Test: `DocAssistant.AIService/tests/test_rabbitmq_infrastructure.py`

**Interfaces:**
- Produces: `_setup_infrastructure` declares the five `QueueNames` queues with `durable=True` and no `arguments`, which is equivalent to what MassTransit declares. DLQ is item 4.9 and out of scope.

- [ ] **Step 1: Write the failing test**

```python
def test_queues_declared_durable_without_ttl():
    conn = RabbitMQConnection.__new__(RabbitMQConnection)  # skip connect
    conn.channel = Mock()
    conn._setup_infrastructure()
    declared = {c.kwargs["queue"]: c.kwargs for c in conn.channel.queue_declare.call_args_list}
    assert set(declared) == {"documents.uploaded", "documents.results",
                             "chat.messages.sent", "chat.messages.responses", "chat.deleted"}
    for kwargs in declared.values():
        assert kwargs["durable"] is True
        assert not kwargs.get("arguments")
```

- [ ] **Step 2: Run the test to verify it fails**

Run: `.venv/Scripts/python -m pytest tests/test_rabbitmq_infrastructure.py -v`
Expected: FAIL. `arguments` is `{'x-message-ttl': 300000}`.

- [ ] **Step 3: Remove `queue_args` and the `arguments=` keyword from all five `queue_declare` calls**

- [ ] **Step 4: Run the tests to verify they pass**

Run: `.venv/Scripts/python -m pytest -v`
Expected: all pass (7).

- [ ] **Step 5: Commit**

```bash
git add DocAssistant.AIService/consumers/rabbitmq.py DocAssistant.AIService/tests/test_rabbitmq_infrastructure.py
git commit -m "fix(ai-service): declare queues without TTL to match MassTransit"
```

---

### Task 4: `MessageRole` becomes an enum (TODO 1.2)

**Files:**
- Modify: `DocAssistant.Tests/DocAssistant.Test.csproj` (add `Microsoft.EntityFrameworkCore.Sqlite` `9.0.11`)
- Create: `DocAssistant.Tests/Infrastructure/SqliteTestDb.cs`
- Modify: `DocAssistant.Gateway/Common/Enums/MessageRole.cs`, `Data/Models/ChatMessage.cs`, `Mappers/ChatMessageMapper.cs`, `Dtos/ChatMessage/ChatMessageResponse.cs`, `Repositories/ChatMessageRepository.cs:35-41`
- Test: `DocAssistant.Tests/Data/ChatMessagePersistenceTests.cs`

**Interfaces:**
- Produces: `[JsonConverter(typeof(JsonStringEnumConverter))] public enum MessageRole { User = 0, Assistant = 1 }` in namespace `DocAssistant.Gateway.Common.Enums`. The attribute makes the API, SignalR and the DTOs serialize it as `"User"` / `"Assistant"`.
- Produces: `ChatMessage.Role` is of type `MessageRole`. `ChatMessageMapper.ToModelFromRequest(this ChatMessageRequest, Guid chatId, MessageRole role)`. `ChatMessageResponse.Role` is of type `MessageRole`. The `HasConversion<int>()` in `AppDbContext` stays.
- Produces (test infrastructure for Tasks 5 and 6): `public sealed class SqliteTestDb : IDisposable` in namespace `DocAssistant.Tests.Infrastructure`. Its constructor opens a `SqliteConnection("DataSource=:memory:;Foreign Keys=True")` and runs `EnsureCreated`. `public AppDbContext CreateContext()` returns a new context on that same open connection.

- [ ] **Step 1: Write the failing test**

```csharp
[Fact]
public async Task UserMessage_RoundTripsRole_AndIsStoredAsInteger()
{
    using var db = new SqliteTestDb();
    await using (var ctx = db.CreateContext())
    {
        var chat = new Chat { Name = "t" };
        ctx.Chats.Add(chat);
        ctx.ChatMessages.Add(new ChatMessage { ChatId = chat.Id, Role = MessageRole.User, Content = "hi" });
        await ctx.SaveChangesAsync();
    }
    await using var read = db.CreateContext();
    Assert.Equal(MessageRole.User, (await read.ChatMessages.SingleAsync()).Role);
    Assert.Equal(0, await read.Database.SqlQueryRaw<int>("SELECT \"Role\" AS \"Value\" FROM \"ChatMessages\"").SingleAsync());
}

[Fact]
public void MessageRole_SerializesAsName() =>
    Assert.Equal("\"Assistant\"", JsonSerializer.Serialize(MessageRole.Assistant));
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test DocAssistant.Tests/DocAssistant.Test.csproj --filter FullyQualifiedName~ChatMessagePersistenceTests`
Expected: the first test fails with a `FormatException` (or `InvalidCastException`) from `SaveChangesAsync`, because `"USER"` cannot be converted to `int`. The second fails because the serialized value is `"\"ASSISTANT\""`.

- [ ] **Step 3: Make the type changes listed under Interfaces**

The temporary repository line becomes `m.Role == MessageRole.Assistant`; Task 5 replaces that method.

- [ ] **Step 4: Run the tests to verify they pass, and build the solution**

Run: `dotnet build DocAssistant.sln && dotnet test DocAssistant.Tests/DocAssistant.Test.csproj`
Expected: build succeeds, all tests pass.

- [ ] **Step 5: Commit**

```bash
git add DocAssistant.Tests DocAssistant.Gateway
git commit -m "fix(gateway): make MessageRole an enum persisted as integer"
```

---

### Task 5: Replies are de-duplicated by `ReplyToMessageId` (TODO 1.6, Gateway side of 1.3/1.5)

**Files:**
- Create: `DocAssistant.Gateway/Repositories/ReplySaveResult.cs`
- Modify: `Data/Models/ChatMessage.cs`, `Data/AppDbContext.cs`, `Repositories/IChatMessageRepository.cs`, `Repositories/ChatMessageRepository.cs`, `Consumers/ChatMessageResponseConsumer.cs`
- Test: `DocAssistant.Tests/Repositories/ChatMessageRepositoryTests.cs`, `DocAssistant.Tests/Consumers/ChatMessageResponseConsumerTests.cs`, `DocAssistant.Tests/Contracts/AiServiceMessageContractTests.cs`

**Interfaces:**
- Consumes: `SqliteTestDb` and `MessageRole` (Task 4).
- Produces: `public Guid? ReplyToMessageId { get; set; }` on `ChatMessage`, with a unique index in `AppDbContext`: `HasIndex(m => m.ReplyToMessageId).IsUnique()`.
- Produces: `public enum ReplySaveResult { Created, Duplicate, ChatNotFound }`.
- Produces: `Task<ReplySaveResult> TryCreateReplyAsync(ChatMessage reply, CancellationToken cancellationToken = default)` on `IChatMessageRepository`. It replaces `ExistsResponseForMessageAsync`, which is deleted. It inserts first. On `DbUpdateException` it detaches the entity and returns `Duplicate` if a row with the same `ReplyToMessageId` exists, `ChatNotFound` if `reply.ChatId` has no chat, and otherwise rethrows. It throws `ArgumentException` when `reply.ReplyToMessageId` is null. Because the method inserts first, the second test below exercises the same code path a concurrent redelivery takes.
- Consumer behaviour: it builds `ChatMessage { ChatId, Role = Assistant, Content = response.Response, Timestamp = DateTime.UtcNow, ReplyToMessageId = response.MessageId }`. The Gateway owns the timestamp, so the event's timestamp is not used. `Created` sends the `ReceiveMessage` SignalR push (payload as today). `Duplicate` and `ChatNotFound` log a warning and return without throwing.

- [ ] **Step 1: Write the failing repository tests** (Sqlite; a chat with one user message is seeded)

```csharp
TryCreateReply_FirstTime_ReturnsCreated                 // == Created; 1 assistant row
TryCreateReply_SameReplyToTwice_ReturnsDuplicate        // 2nd call on a fresh context == Duplicate; still 1 assistant row; no throw
TryCreateReply_ChatMissing_ReturnsChatNotFound          // reply.ChatId = Guid.NewGuid() → ChatNotFound; 0 assistant rows
TryCreateReply_WithoutReplyTo_Throws                    // Assert.ThrowsAsync<ArgumentException>
```

- [ ] **Step 2: Write the failing consumer tests** (Moq: `IChatMessageRepository`, `IHubContext<ChatHub>` → `IHubClients.Group(chatId)` → `IClientProxy`, `ConsumeContext<ChatMessageResponseEvent>.Message`)

```csharp
Consume_Success_SavesAssistantReplyLinkedToUserMessage
    // event.Timestamp = new DateTime(2026,1,1,0,0,0,DateTimeKind.Unspecified)
    // captured reply: Role == Assistant, ReplyToMessageId == event.MessageId, Timestamp.Kind == Utc
    // proxy.SendCoreAsync("ReceiveMessage", ...) verified Times.Once
Consume_Duplicate_DoesNotNotifyClients        // repo returns Duplicate → SendCoreAsync Times.Never, no throw
Consume_ChatNotFound_CompletesWithoutThrowing // repo returns ChatNotFound → no throw, SendCoreAsync Times.Never
```

- [ ] **Step 3: Write the contract tests.** They pin the payload Python produces after Task 2.

```csharp
[Fact]
public void PythonChatResponse_DeserializesWithMassTransitOptions()
{
    const string json = """{"chat_id":"6f1c2d3e-0000-4000-8000-000000000001","message_id":"9a2b3c4d-0000-4000-8000-000000000002","response":"r","is_success":true,"confidence_score":0.0,"error_message":null,"timestamp":"2026-12-04T10:00:00.123Z","correlation_id":null}""";
    var evt = JsonSerializer.Deserialize<ChatMessageResponseEvent>(json, SystemTextJsonMessageSerializer.Options)!;
    Assert.Equal(Guid.Parse("6f1c2d3e-0000-4000-8000-000000000001"), evt.ChatId);
    Assert.Equal(Guid.Parse("9a2b3c4d-0000-4000-8000-000000000002"), evt.MessageId);
    Assert.Equal(DateTimeKind.Utc, evt.Timestamp.Kind);
}
// PythonDocumentProcessed_DeserializesWithMassTransitOptions: {"document_id":"<guid>","success":true,...} → DocumentId parsed, Success true
```
(`SystemTextJsonMessageSerializer` is in `MassTransit.Serialization`.)

- [ ] **Step 4: Run the tests to verify they fail**

Run: `dotnet test DocAssistant.Tests/DocAssistant.Test.csproj`
Expected: compile errors for `TryCreateReplyAsync`, `ReplySaveResult` and `ReplyToMessageId`. Once those compile, the repository and consumer tests fail. The contract tests should already pass, which confirms that the Gateway side needed no change.

- [ ] **Step 5: Implement the model, index, repository method, and consumer changes listed under Interfaces**

- [ ] **Step 6: Run the tests to verify they pass**

Run: `dotnet test DocAssistant.Tests/DocAssistant.Test.csproj`
Expected: all pass.

- [ ] **Step 7: Commit**

```bash
git add DocAssistant.Gateway DocAssistant.Tests
git commit -m "fix(gateway): de-duplicate AI replies by ReplyToMessageId"
```

---

### Task 6: Response DTOs for the chat endpoints (TODO 1.8 → 3.1)

**Files:**
- Create: `DocAssistant.Gateway/Dtos/Chat/ChatDto.cs`, `Dtos/Chat/ChatDetailDto.cs`, `Dtos/ChatMessage/ChatMessageDto.cs`, `Mappers/ChatMapper.cs`
- Modify: `Mappers/ChatMessageMapper.cs`, `Services/IChatService.cs`, `Services/ChatService.cs` (`GetAllAsync`, `GetByIdAsync`)
- Test: `DocAssistant.Tests/Mappers/ChatMapperTests.cs`

**Interfaces:**
- Consumes: `ChatMessage.ReplyToMessageId` (Task 5) and `MessageRole` (Task 4).
- Produces:
  - `public record ChatDto(Guid Id, string Name, DateTime CreatedAt);`
  - `public record ChatMessageDto(Guid Id, MessageRole Role, string Content, DateTime Timestamp, Guid? ReplyToMessageId);`
  - `public record ChatDetailDto(Guid Id, string Name, DateTime CreatedAt, IReadOnlyList<ChatMessageDto> Messages);`
  - `ChatMapper.ToDto(this Chat)`, `ChatMapper.ToDetailDto(this Chat)` (messages ordered ascending by `Timestamp`), `ChatMessageMapper.ToDto(this ChatMessage)`
  - `IChatService.GetAllAsync() : Task<List<ChatDto>>`, `IChatService.GetByIdAsync(Guid) : Task<ChatDetailDto?>`. `ChatController` needs no edits beyond what compiles.

- [ ] **Step 1: Write the failing tests**

```csharp
ToDetailDto_OrdersMessagesByTimestamp        // messages added t+2s, t, t+1s → Timestamps ascending
ToDetailDto_ChatWithoutMessages_ReturnsEmptyList   // Messages is not null, Count == 0
ToDetailDto_SerializesWithoutCycle_RoleAsName
    // chat whose message.Chat == chat (back-reference)
    // var json = JsonSerializer.Serialize(chat.ToDetailDto(), JsonSerializerOptions.Web);
    // Assert.Contains("\"role\":\"Assistant\"", json)
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test DocAssistant.Tests/DocAssistant.Test.csproj --filter FullyQualifiedName~ChatMapperTests`
Expected: compile error, because `ToDetailDto` does not exist.

- [ ] **Step 3: Implement the DTOs and mappers, and switch the two service methods to return them**

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet build DocAssistant.sln && dotnet test DocAssistant.Tests/DocAssistant.Test.csproj`
Expected: build succeeds, all pass.

- [ ] **Step 5: Commit**

```bash
git add DocAssistant.Gateway DocAssistant.Tests
git commit -m "fix(gateway): return DTOs from chat endpoints to avoid JSON cycles"
```

---

### Task 7: Migrations committed, applied in development, documented (TODO 1.7)

**Files:**
- Modify: `.gitignore` (delete the bare `Migrations` line near line 368; keep `MigrationBackup/`), `DocAssistant.Gateway/Program.cs`, `README.md`
- Create: `DocAssistant.Gateway/Migrations/<timestamp>_AddReplyToMessageId.cs` (+ `.Designer.cs`); commit the existing `20260225191230_InitialCommit*.cs` and `AppDbContextModelSnapshot.cs`

**Interfaces:**
- Consumes: the model from Tasks 4–5.
- Produces: in `Program.Main`, after `builder.Build()` and only when `app.Environment.IsDevelopment()`, a scoped `AppDbContext` runs `await db.Database.MigrateAsync()`.

- [ ] **Step 1: Install the EF CLI**

Run: `dotnet tool install --global dotnet-ef --version 9.0.11`
Expected: `dotnet ef --version` prints `9.0.11`.

- [ ] **Step 2: Un-ignore the migrations and add a new one**

Delete the `Migrations` line from `.gitignore`.
Run: `dotnet ef migrations add AddReplyToMessageId --project DocAssistant.Gateway`
Expected: the new migration's `Up` contains only `AddColumn<Guid>("ReplyToMessageId", "ChatMessages", nullable: true)` and `CreateIndex("IX_ChatMessages_ReplyToMessageId", unique: true)`. If it contains anything else (model drift since `InitialCommit`), stop and report the diff rather than committing it.

- [ ] **Step 3: Add the development auto-migrate to `Program.cs`**

- [ ] **Step 4: Update `README.md` section "2. Run the Gateway Service"**

Replace "apply database migrations" with the commands: `dotnet tool install --global dotnet-ef --version 9.0.11` and `dotnet ef database update`, plus a note that Development applies migrations on startup. Fix the URLs to `https://localhost:7214` / `http://localhost:5010`, which match `launchSettings.json`. Add an "Upgrading from an earlier checkout" note. It says to delete the five queues once, because they were declared with a TTL: `docker exec doc-assistant-rabbitmq rabbitmqctl delete_queue <name>` for `documents.uploaded`, `documents.results`, `chat.messages.sent`, `chat.messages.responses` and `chat.deleted`. It warns that this discards any pending messages.

- [ ] **Step 5: Apply the migration to the local database**

Run (with `docker compose up -d postgres`): `dotnet ef database update --project DocAssistant.Gateway`
Expected: `Applying migration '…_AddReplyToMessageId'` then `Done.`

- [ ] **Step 6: Commit**

```bash
git add .gitignore README.md DocAssistant.Gateway/Program.cs DocAssistant.Gateway/Migrations
git commit -m "chore(gateway): track EF migrations, auto-migrate in development, document setup"
```

---

### Task 8: End-to-end smoke test and TODO update (all of §1)

**Files:**
- Modify: `TODO.md` (tick 1.1–1.8)

- [ ] **Step 1: Start the infrastructure and reset the queues**

Run: `docker compose up -d rabbitmq postgres minio qdrant`. Once they are healthy, run the five `rabbitmqctl delete_queue` commands from the README.
Expected: each prints `Deleting queue '<name>' ...` (or "not found", which is fine).

- [ ] **Step 2: Start both services**

Run: `dotnet run --project DocAssistant.Gateway --launch-profile http`, and in `DocAssistant.AIService/`, `.venv/Scripts/python main.py`.
Expected: the Gateway listens on `http://localhost:5010`. The AI Service logs `Document Consumer Started` with no `PRECONDITION_FAILED`.

- [ ] **Step 3: Drive the flow**

```bash
curl -s -X POST localhost:5010/api/chats -H "Content-Type: application/json" -d '{"name":"smoke"}'          # → chatId
curl -s -X POST localhost:5010/api/chats/<chatId>/files -F "files=@DocAssistant.AIService/uploaded_test_files/sample.pdf"   # → 202
# wait for the Gateway log "Document <id> updated to Completed"
curl -s -X POST localhost:5010/api/chats/<chatId>/message -H "Content-Type: application/json" -d '{"content":"What is this document about?"}'
# wait for the Gateway log "Saved AI response"
curl -s localhost:5010/api/chats/<chatId>
```
Expected: the last call returns two messages, `"role":"User"` then `"role":"Assistant"`. The assistant message's `replyToMessageId` equals the user message's `id`, and its content contains `[Match 1 - Score:` (raw chunks, since LLM generation is item 2.1). The Gateway logs show no `FormatException`, `Guid.Empty`, `Kind=Unspecified` or JSON cycle errors.

- [ ] **Step 4: Verify the rows in Postgres**

Run: `docker exec postgres-doc-assistant-gateway psql -U postgres -d doc-assistant-gateway-db -c 'SELECT "Role","ReplyToMessageId" IS NOT NULL AS is_reply FROM "ChatMessages" ORDER BY "Timestamp";'`
Expected: two rows, `0 | f` and `1 | t`.

- [ ] **Step 5: Run all test suites**

Run: `dotnet test DocAssistant.Tests/DocAssistant.Test.csproj` and, in `DocAssistant.AIService/`, `.venv/Scripts/python -m pytest`
Expected: both green.

- [ ] **Step 6: Tick items 1.1–1.8 in `TODO.md` and commit**

```bash
git add TODO.md
git commit -m "docs: mark TODO section 1 critical bugs as fixed"
```
