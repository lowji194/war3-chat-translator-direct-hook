namespace War3ChatTranslator;

public sealed record MemoryChatLine(string Player, string Message, string ColorHex);

public sealed record TranslatedChatEvent(
    string Original,
    string Translated,
    string PlayerName,
    string Direction,
    string ColorHex);
