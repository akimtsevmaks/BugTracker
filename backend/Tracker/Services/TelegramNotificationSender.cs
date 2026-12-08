using System.Text.Json;

namespace Tracker.Services;

public sealed class TelegramNotificationSender(HttpClient http, IConfiguration configuration)
{
    public async Task SendAsync(long chatId, string text, CancellationToken ct)
    {
        var token = configuration["TELEGRAM_BOT_TOKEN"];
        if (string.IsNullOrWhiteSpace(token))
            throw new InvalidOperationException("Не задан TELEGRAM_BOT_TOKEN");

        using var response = await http.PostAsJsonAsync(
            $"bot{token}/sendMessage", new { chat_id = chatId, text }, ct);

        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<JsonElement>(ct);

        if (result.ValueKind != JsonValueKind.Object ||
            !result.TryGetProperty("ok", out var ok) || ok.ValueKind != JsonValueKind.True)
            throw new InvalidDataException("Telegram не подтвердил отправку сообщения");
    }
}