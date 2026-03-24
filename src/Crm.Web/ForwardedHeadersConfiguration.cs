using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;

namespace Crm.Web;

/// <summary>
/// 僅在設定 <c>ForwardedHeaders:TrustedNetworks</c>／<c>TrustedProxies</c> 時信任轉送標頭；
/// 未設定時保留預設（僅本機），避免任意客戶端偽造 X-Forwarded-*。
/// </summary>
internal sealed class ConfigureForwardedHeadersOptions : IConfigureOptions<ForwardedHeadersOptions>
{
    private readonly IConfiguration _configuration;

    public ConfigureForwardedHeadersOptions(IConfiguration configuration) => _configuration = configuration;

    public void Configure(ForwardedHeadersOptions options)
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

        var networks = _configuration.GetSection("ForwardedHeaders:TrustedNetworks").Get<string[]>()
            ?? Array.Empty<string>();
        var proxies = _configuration.GetSection("ForwardedHeaders:TrustedProxies").Get<string[]>()
            ?? Array.Empty<string>();

        var hasTrusted = networks.Length > 0 || proxies.Length > 0;
        if (!hasTrusted)
        {
            // 不呼叫 Clear()：沿用 KnownNetworks／KnownProxies 預設值（僅 loopback）
            return;
        }

        options.KnownNetworks.Clear();
        options.KnownProxies.Clear();

        // 本機探測／診斷仍視為信任來源
        options.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(IPAddress.Parse("127.0.0.0"), 8));
        options.KnownProxies.Add(IPAddress.Loopback);
        options.KnownProxies.Add(IPAddress.IPv6Loopback);

        foreach (var cidr in networks)
        {
            if (string.IsNullOrWhiteSpace(cidr)) continue;
            if (TryParseCidr(cidr.Trim(), out var net))
                options.KnownNetworks.Add(net);
        }

        foreach (var ip in proxies)
        {
            if (string.IsNullOrWhiteSpace(ip)) continue;
            if (IPAddress.TryParse(ip.Trim(), out var addr))
                options.KnownProxies.Add(addr);
        }
    }

    private static bool TryParseCidr(string text, out Microsoft.AspNetCore.HttpOverrides.IPNetwork network)
    {
        network = null!;
        var parts = text.Split('/', 2, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2) return false;
        if (!IPAddress.TryParse(parts[0], out var ip)) return false;
        if (!int.TryParse(parts[1], out var prefixLen)) return false;
        var max = ip.AddressFamily == AddressFamily.InterNetwork ? 32 : 128;
        if (prefixLen < 0 || prefixLen > max) return false;
        network = new Microsoft.AspNetCore.HttpOverrides.IPNetwork(ip, prefixLen);
        return true;
    }
}
