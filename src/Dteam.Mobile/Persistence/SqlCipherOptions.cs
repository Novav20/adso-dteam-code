namespace Dteam.Mobile.Persistence;

public sealed record SqlCipherOptions(
    string DatabasePath,
    string EncryptionKey,
    int BusyTimeoutMs = 5000);
