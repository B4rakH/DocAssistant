using System.Text.Json;
using DocAssistant.Gateway.Data.Models;
using DocAssistant.Gateway.Mappers;
using MassTransit.Serialization;

namespace DocAssistant.Tests.Mappers
{
    public class DocumentMapperTests
    {
        [Fact]
        public void ToUploadedEventFromModel_SendsOriginalFileNameAsFileName()
        {
            var document = new Document
            {
                ChatId = Guid.NewGuid(),
                FileName = "report.pdf",
                FilePath = "chat/abc.pdf"
            };

            var evt = document.ToUploadedEventFromModel();
            var json = JsonDocument.Parse(JsonSerializer.Serialize(evt, SystemTextJsonMessageSerializer.Options));

            Assert.Equal("report.pdf", evt.FileName);
            Assert.Equal("report.pdf", json.RootElement.GetProperty("file_name").GetString());
        }
    }
}
