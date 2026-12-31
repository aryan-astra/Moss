using Moss.Windows;

internal static class MossServiceChecks
{
    public static void Run()
    {
        const string valid = "http://127.0.0.1:8787";
        if (MossService.LocalOrigin(valid)?.Port != 8787 || MossService.LocalOrigin(valid + "/") == null)
            throw new Exception("Local support preview is unavailable.");
        foreach (string? setting in new[] { null, "", "ftp://127.0.0.1:8787", "https://example.org",
            "http://localhost:8787", "http://127.1:8787", "http://127.0.0.1:80", valid + "/v1",
            valid + "@example.org", "http://user@127.0.0.1:8787", valid + "#hash", valid + "?query=1",
            valid + "/../", valid + " ", "http://0.0.0.0:8787", "http://192.168.0.100:8787" })
            if (MossService.LocalOrigin(setting) != null)
                throw new Exception("Unexpected local support origin.");
        foreach (string json in new[] { "{}", "null", "[]", "<html>", """{"accepted":true}""",
            """{"accepted":"1"}""", """{"accepted":2}""" })
            if (MossService.Accepted(System.Text.Encoding.UTF8.GetBytes(json)))
                throw new Exception("A failed upload appeared successful.");
        if (!MossService.Accepted("{\"accepted\":1}"u8.ToArray()) ||
            !MossService.Accepted("{\"accepted\":0}"u8.ToArray()))
            throw new Exception("An acknowledged report would be retried.");
    }
}
