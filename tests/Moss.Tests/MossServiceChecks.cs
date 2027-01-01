internal static class MossServiceChecks
{
    public static void Run()
    {
        const string valid = "http://127.0.0.1:8787";
        const string service = "https://reports-2.moss.example";
        if (MossService.ResolveOrigin("disabled\r\n", valid)?.Port != 8787 ||
            MossService.ResolveOrigin("disabled", "https://example.org") != null ||
            MossService.ResolveOrigin(service + "\n", valid)?.GetLeftPart(UriPartial.Authority) != service ||
            MossService.ResolveOrigin(service, null)?.GetLeftPart(UriPartial.Authority) != service)
            throw new Exception("Packaged origin did not take precedence over local development.");
        foreach (var config in new[] { "", " disabled", "disabled\n\n", "disabled\n" + service, "http://moss.example",
            "https://example", "https://localhost", "https://local.localhost", "https://127.0.0.1",
            "https://[::1]", "https://0x7f.0x1", "https://user@reports.example", "https://reports.example:443",
            "https://moss..example", "https://-bad.example", "https://bad-.example", "https://a.123",
            "https://Moss.example", "https://møss.example", "https://m_ss.example",
            "https://" + new string('a', 64) + ".example",
            "https://" + string.Join(".", Enumerable.Repeat(new string('a', 63), 4)),
            service + ".", service + "/", service + " ", service + "/v1", service + "#hash", service + "?q=1" })
            if (MossService.ResolveOrigin(config, valid) != null)
                throw new Exception("Invalid packaged origin enabled a service.");
        if (MossService.LocalOrigin(valid)?.Port != 8787 || MossService.LocalOrigin(valid + "/") == null)
            throw new Exception("Local support preview is unavailable.");
        foreach (string? setting in new[] { null, "", "ftp://127.0.0.1:8787", "https://example.org",
            "http://localhost:8787", "http://127.1:8787", "http://127.0.0.1:80", valid + "/v1",
            valid + "@example.org", "http://user@127.0.0.1:8787", valid + "#hash", valid + "?query=1",
            valid + "/../", valid + " ", "http://0.0.0.0:8787", "http://192.168.0.100:8787" })
            if (MossService.LocalOrigin(setting) != null)
                throw new Exception("Unexpected local support origin.");
        foreach (string json in new[] { "{}", "null", "[]", "<html>", """{"accepted":true}""",
            """{"accepted":"1"}""", """{"accepted":2}""", """{"accepted":0,"accepted":1}""" })
            if (MossService.Accepted(System.Text.Encoding.UTF8.GetBytes(json)))
                throw new Exception("A failed upload appeared successful.");
        if (!MossService.Accepted("{\"accepted\":1}"u8.ToArray()) ||
            !MossService.Accepted("{\"accepted\":0}"u8.ToArray()))
            throw new Exception("An acknowledged report would be retried.");
    }
}
