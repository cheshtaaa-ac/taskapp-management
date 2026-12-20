
namespace TaskApp.Services;

public record GstInfo(
    string Gstin,
    string LegalName,
    string? TradeName,
    string? Status,
    string? Address,
    string Source
);

public class GstException(string msg) : Exception(msg);

public interface IGstLookup
{
    Task<GstInfo> Lookup(string gstin, string captcha);
}

// Temporary development-only implementation.
// This is NOT a real GST verification.
public class DevGst : IGstLookup
{
    public Task<GstInfo> Lookup(string g, string c) =>
        Task.FromResult(
            new GstInfo(g, "Test Pvt Ltd", null, "Active", "Delhi", "DEV-MOCK")
        );
}
