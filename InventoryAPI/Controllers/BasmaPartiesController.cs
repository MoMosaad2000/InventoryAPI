using Microsoft.AspNetCore.Mvc;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace InventoryAPI.Controllers
{
    [ApiController]
    [Route("api/basma")]
    public class BasmaPartiesController : ControllerBase
    {
        private readonly IHttpClientFactory _http;

        // ✅ استخدمهم زي ما هما (بدون decode)
        private const string BASMA_USER = "ZmFyYWg";
        private const string BASMA_PASS = "Wm1GeVlXZw";

        private const string CUST_URL = "https://www.basma.saudisea.com.sa/account/cust";
        private const string SUP_URL = "https://www.basma.saudisea.com.sa/account/sup";

        public BasmaPartiesController(IHttpClientFactory http)
        {
            _http = http;
        }

        public class PartyVm
        {
            public string accountCode { get; set; } = "";
            public string accountName { get; set; } = "";
            public string? mobile { get; set; }
            public string? taxNumber { get; set; }
            public string? address { get; set; }
            public string partyType { get; set; } = "";
        }

        [HttpGet("customers")]
        public Task<IActionResult> Customers() => Fetch(CUST_URL, "customer");

        [HttpGet("suppliers")]
        public Task<IActionResult> Suppliers() => Fetch(SUP_URL, "supplier");

        private async Task<IActionResult> Fetch(string url, string type)
        {
            try
            {
                var client = _http.CreateClient();

                // ✅ Basic Auth الصح
                var basic = Convert.ToBase64String(
                    Encoding.UTF8.GetBytes($"{BASMA_USER}:{BASMA_PASS}")
                );

                var req = new HttpRequestMessage(HttpMethod.Get, url);

                req.Headers.Authorization = new AuthenticationHeaderValue("Basic", basic);
                req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

                // 🔥 مهم لبعض السيرفرات
                req.Headers.Add("User-Agent", "Mozilla/5.0");

                var res = await client.SendAsync(req);
                var body = await res.Content.ReadAsStringAsync();

                // ❌ لو فشل
                if (!res.IsSuccessStatusCode)
                {
                    return StatusCode((int)res.StatusCode, new
                    {
                        message = "Basma request failed",
                        status = (int)res.StatusCode,
                        endpoint = url,
                        response = body
                    });
                }

                // ❌ لو رجع HTML (login غالباً)
                if (body.TrimStart().StartsWith("<"))
                {
                    return StatusCode(502, new
                    {
                        message = "Basma returned HTML (likely login page)",
                        sample = body.Length > 300 ? body.Substring(0, 300) : body
                    });
                }

                using var doc = JsonDocument.Parse(body);

                if (doc.RootElement.ValueKind != JsonValueKind.Array)
                {
                    return Ok(new List<PartyVm>());
                }

                var list = new List<PartyVm>();

                foreach (var el in doc.RootElement.EnumerateArray())
                {
                    var code =
                        Get(el, "cust_ID") ??
                        Get(el, "splY_ID") ?? "";

                    var name =
                        Get(el, "cust_NAME") ??
                        Get(el, "splY_NAME") ?? "";

                    if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
                        continue;

                    list.Add(new PartyVm
                    {
                        accountCode = code.Trim(),
                        accountName = name.Trim(),
                        mobile = Normalize(Get(el, "mobl")),
                        taxNumber = Normalize(Get(el, "taxNumber")),
                        address = Normalize(Get(el, "adrs")),
                        partyType = type
                    });
                }

                return Ok(list.OrderBy(x => x.accountName).ToList());
            }
            catch (Exception ex)
            {
                return StatusCode(500, new
                {
                    success = false,
                    message = "Internal error",
                    error = ex.ToString() // 🔥 full debug
                });
            }
        }

        private static string? Get(JsonElement el, string prop)
        {
            if (!el.TryGetProperty(prop, out var v)) return null;
            if (v.ValueKind == JsonValueKind.Null) return null;
            return v.ToString();
        }

        private static string? Normalize(string? val)
        {
            if (string.IsNullOrWhiteSpace(val)) return null;
            var v = val.Trim();
            if (v == "0" || v == "0000") return null;
            return v;
        }
    }
}