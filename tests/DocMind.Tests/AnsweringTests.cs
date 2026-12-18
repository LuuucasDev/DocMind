using DocMind.Core.Answering;
using DocMind.Core.Retrieval;
using DocMind.Core.Storage;
using DocMind.Infrastructure.Ai;
using Microsoft.Extensions.AI;

namespace DocMind.Tests;

public class AnsweringTests
{
    private static readonly IReadOnlyList<RetrievedChunk> Sources =
    [
        new(new Chunk(Guid.NewGuid(), Guid.NewGuid(), "Refund Policy", 0, "Refund Policy › Processing time",
            "Approved refunds are credited back to the original card within 7 business days.", []), 0.03, 1, 1),
    ];

    [Fact]
    public void Grounding_validator_rejects_quotes_that_are_not_in_the_source()
    {
        var answer = new GeneratedAnswer(true, "x", [new Citation(1, "credited back to the original card within 7 business days"), new Citation(1, "refunds are instant"), new Citation(9, "anything")]);

        var (citations, score) = GroundingValidator.Verify(answer, Sources);

        citations.Select(c => c.Verified).Should().Equal(true, false, false);
        score.Should().Be(0.33);
    }

    [Fact]
    public async Task Claude_generator_sends_numbered_sources_and_returns_typed_answer()
    {
        var chat = new StubChatClient("""{"answerable":true,"answer":"Within 7 business days [1].","citations":[{"source":1,"quote":"within 7 business days"}]}""");

        var answer = await new ClaudeAnswerGenerator(chat).GenerateAsync("How long do refunds take?", Sources, TestContext.Current.CancellationToken);

        answer.Citations.Should().ContainSingle(c => c.Source == 1);
        var prompt = string.Join("\n", chat.LastMessages.Select(m => m.Text));
        prompt.Should().Contain("<source id=\"1\" document=\"Refund Policy\"").And.Contain("Use ONLY the numbered sources");
    }

    private sealed class StubChatClient(string response) : IChatClient
    {
        public IReadOnlyList<ChatMessage> LastMessages { get; private set; } = [];

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            LastMessages = messages.ToList();
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, response)));
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() { }
    }
}
