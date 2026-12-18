using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DocMind.Tests;

public class ApiTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Sample_corpus_is_seeded_and_questions_are_answered_with_verified_citations()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/ask", new { question = "What is the minimum password length?" }, TestContext.Current.CancellationToken);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        body.GetProperty("answer").GetString().Should().Contain("14 characters");
        body.GetProperty("citations")[0].GetProperty("verified").GetBoolean().Should().BeTrue();
        body.GetProperty("sources")[0].GetProperty("document").GetString().Should().Be("Information Security Policy");
    }

    [Fact]
    public async Task Uploaded_document_becomes_searchable_and_can_be_deleted()
    {
        using var form = new MultipartFormDataContent { { new ByteArrayContent(Encoding.UTF8.GetBytes("# Parking\n\nEmployees get a free parking spot on level -2.")), "file", "parking.md" } };
        var created = await _client.PostAsync("/api/v1/documents", form, TestContext.Current.CancellationToken);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken)).GetProperty("id").GetString();

        var hits = await _client.GetFromJsonAsync<JsonElement>("/api/v1/search?q=parking spot", TestContext.Current.CancellationToken);
        hits[0].GetProperty("document").GetString().Should().Be("Parking");

        (await _client.DeleteAsync($"/api/v1/documents/{id}", TestContext.Current.CancellationToken)).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Unsupported_file_type_and_empty_question_are_rejected()
    {
        using var form = new MultipartFormDataContent { { new ByteArrayContent([1, 2, 3]), "file", "virus.exe" } };
        (await _client.PostAsync("/api/v1/documents", form, TestContext.Current.CancellationToken)).StatusCode.Should().Be(HttpStatusCode.UnsupportedMediaType);
        (await _client.PostAsJsonAsync("/api/v1/ask", new { question = " " }, TestContext.Current.CancellationToken)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
