using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using price_web_api.Data;
using price_web_api.Models;
using price_web_api.Services;
using Xunit;

namespace price_web_api.Tests;

public class RecordEndpointTests
{
    [Fact]
    public async Task PriceDefaultsToUsdAndCurrencyIsReturnedInJsonAndXml()
    {
        await using var api = await TestApi.StartAsync();
        var response = await api.Client.PostAsJsonAsync("/addpricerecord", new
        {
            symbol = " v3aa ", date = "2026-12-01", price = 100.25m
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("USD", created.GetProperty("currency").GetString());
        Assert.Equal("V3AA", created.GetProperty("symbol").GetString());
        var json = await api.Client.GetFromJsonAsync<JsonElement>(response.Headers.Location + "?currency=USD");
        Assert.Equal("USD", json.GetProperty("currency").GetString());
        Assert.Contains("<currency>USD</currency>", await api.Client.GetStringAsync("/pricerecord.xml/V3AA/2026-12-01?currency=USD"));

        // Preserve the existing price API's update-and-conflict response.
        var update = await api.Client.PostAsJsonAsync("/addpricerecord", new
        {
            symbol = "v3aa", date = "2026-12-01", price = 101m, currency = " eur "
        });
        Assert.Equal(HttpStatusCode.Conflict, update.StatusCode);
        var updated = await api.Client.GetFromJsonAsync<JsonElement>(response.Headers.Location);
        Assert.Equal("EUR", updated.GetProperty("currency").GetString());
        Assert.Equal(101m, updated.GetProperty("price").GetDecimal());
        await using var scope = api.App.Services.CreateAsyncScope();
        Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<PriceContext>().PriceRecords.CountAsync());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("US")]
    [InlineData("USDD")]
    [InlineData("U1D")]
    [InlineData("€UR")]
    public async Task PriceRejectsInvalidExplicitCurrency(string? currency)
    {
        await using var api = await TestApi.StartAsync();
        var response = await api.Client.PostAsJsonAsync("/addpricerecord", new
        {
            symbol = "V3AA", date = "2026-12-01", price = 100m, currency
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await using var scope = api.App.Services.CreateAsyncScope();
        Assert.Empty(await scope.ServiceProvider.GetRequiredService<PriceContext>().PriceRecords.ToListAsync());
    }

    [Fact]
    public async Task FxSubmissionNormalizesPairAndUpdatesOnlyThatPairAndDate()
    {
        await using var api = await TestApi.StartAsync();
        var created = await api.Client.PostAsJsonAsync("/addfxrecord", new
        {
            baseCurrency = " usd ", quoteCurrency = "eur", date = "2026-12-01", rate = 0.91234567m
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal("/fxrecord/USD/EUR/2026-12-01", created.Headers.Location?.OriginalString);
        var body = await created.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("USD", body.GetProperty("baseCurrency").GetString());
        Assert.Equal("EUR", body.GetProperty("quoteCurrency").GetString());
        Assert.Equal(0.91234567m, body.GetProperty("rate").GetDecimal());
        var fetched = await api.Client.GetFromJsonAsync<JsonElement>(created.Headers.Location);
        Assert.Equal(0.91234567m, fetched.GetProperty("rate").GetDecimal());
        Assert.Equal("2026-12-01", fetched.GetProperty("date").GetString());
        Assert.False(fetched.TryGetProperty("dateString", out _));
        Assert.Equal(HttpStatusCode.Created, (await api.Client.PostAsJsonAsync("/addfxrecord", new
        {
            baseCurrency = "USD", quoteCurrency = "EUR", date = "2026-12-02", rate = 0.93m
        })).StatusCode);
        var updated = await api.Client.PostAsJsonAsync("/addfxrecord", new
        {
            baseCurrency = "usd", quoteCurrency = "eur", date = "2026-12-01", rate = 0.92m
        });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        await using var scope = api.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PriceContext>();
        Assert.Equal(2, await db.FxRecords.CountAsync());
        Assert.Equal(0.92m, (await db.FxRecords.FindAsync("USD", "EUR", new DateOnly(2026, 12, 1)))!.rate);
        Assert.Equal(0.93m, (await db.FxRecords.FindAsync("USD", "EUR", new DateOnly(2026, 12, 2)))!.rate);
    }

    [Theory]
    [InlineData("USD", "EUR", "2026-12-01", 0)]
    [InlineData("USD", "EUR", "2026-12-01", -1)]
    [InlineData("USD", "usd", "2026-12-01", 1)]
    [InlineData("US", "EUR", "2026-12-01", 1)]
    [InlineData("USD", "EU1", "2026-12-01", 1)]
    [InlineData("USD", "EUR", "0001-01-01", 1)]
    [InlineData("USD", "EUR", "invalid", 1)]
    public async Task FxRejectsInvalidRecords(string baseCurrency, string quoteCurrency, string date, decimal rate)
    {
        await using var api = await TestApi.StartAsync();
        var response = await api.Client.PostAsJsonAsync("/addfxrecord", new { baseCurrency, quoteCurrency, date, rate });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await using var scope = api.App.Services.CreateAsyncScope();
        Assert.Empty(await scope.ServiceProvider.GetRequiredService<PriceContext>().FxRecords.ToListAsync());
    }

    [Theory]
    [InlineData("{\"baseCurrency\":\"USD\",\"quoteCurrency\":\"EUR\",\"rate\":1}")]
    [InlineData("{\"baseCurrency\":\"USD\",\"quoteCurrency\":\"EUR\",\"date\":\"2026-12-01\"}")]
    [InlineData("null")]
    public async Task FxRejectsMissingFieldsAndEmptyBody(string json)
    {
        await using var api = await TestApi.StartAsync();
        var response = await api.Client.PostAsync("/addfxrecord", new StringContent(json, System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task DeleteEndpointsRemoveOnlyTheSelectedRecords()
    {
        await using var api = await TestApi.StartAsync();
        await api.SeedRecordsAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await api.Client.DeleteAsync("/pricerecord/v3aa/2026-12-01")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.Client.DeleteAsync("/pricerecord/V3AA/2026-12-01")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await api.Client.DeleteAsync("/fxrecord/usd/eur/2026-12-01")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.Client.DeleteAsync("/fxrecord/USD/EUR/2026-12-01")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await api.Client.DeleteAsync("/fxrecord/US/EUR/2026-12-01")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await api.Client.DeleteAsync("/pricerecord/V3AA/invalid")).StatusCode);
        await using var scope = api.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PriceContext>();
        var remainingPrice = Assert.Single(await db.PriceRecords.ToListAsync());
        Assert.Equal(new DateOnly(2026, 12, 2), remainingPrice.date);
        Assert.Equal(2, await db.FxRecords.CountAsync());
        Assert.NotNull(await db.FxRecords.FindAsync("EUR", "USD", new DateOnly(2026, 12, 1)));
        Assert.NotNull(await db.FxRecords.FindAsync("USD", "EUR", new DateOnly(2026, 12, 2)));
        Assert.Single(await db.Investments.ToListAsync());
    }

    [Theory]
    [InlineData("127.0.0.1", true)]
    [InlineData("::1", true)]
    [InlineData("192.168.0.10", true)]
    [InlineData("192.168.1.10", true)]
    [InlineData("192.168.129.10", true)]
    [InlineData("172.17.0.2", true)]
    [InlineData("::ffff:172.18.0.2", true)]
    [InlineData("203.0.113.10", false)]
    [InlineData("::ffff:203.0.113.10", false)]
    [InlineData("2001:db8::1", false)]
    [InlineData("192.168.2.10", false)]
    public async Task BothDeleteRoutesEnforceTheExistingNetworkAllowlist(string remoteIp, bool allowed)
    {
        await using var api = await TestApi.StartAsync();
        await api.SeedRecordsAsync();
        api.Client.DefaultRequestHeaders.Add("X-Test-Remote-IP", remoteIp);
        // Forwarded headers must not let an external caller bypass the peer IP check.
        api.Client.DefaultRequestHeaders.Add("X-Forwarded-For", "127.0.0.1");
        var expected = allowed ? HttpStatusCode.NoContent : HttpStatusCode.Forbidden;
        Assert.Equal(expected, (await api.Client.DeleteAsync("/pricerecord/V3AA/2026-12-01")).StatusCode);
        Assert.Equal(expected, (await api.Client.DeleteAsync("/fxrecord/USD/EUR/2026-12-01")).StatusCode);
        await using var scope = api.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PriceContext>();
        Assert.Equal(allowed ? 1 : 2, await db.PriceRecords.CountAsync());
        Assert.Equal(allowed ? 2 : 3, await db.FxRecords.CountAsync());
    }

    [Fact]
    public async Task FxSubmissionRejectsAnExternalCaller()
    {
        await using var api = await TestApi.StartAsync();
        api.Client.DefaultRequestHeaders.Add("X-Test-Remote-IP", "203.0.113.10");
        var response = await api.Client.PostAsJsonAsync("/addfxrecord", new
        {
            baseCurrency = "USD", quoteCurrency = "EUR", date = "2026-12-01", rate = 0.92m
        });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await using var scope = api.App.Services.CreateAsyncScope();
        Assert.Empty(await scope.ServiceProvider.GetRequiredService<PriceContext>().FxRecords.ToListAsync());
    }

    [Theory]
    [InlineData("/fxrecord/usd/eur/2026-12-01", false)]
    [InlineData("/fxrecord.xml/usd/eur/2026-12-01", true)]
    [InlineData("/fxrecord/%20usd%20/%20eur%20/2026-12-01", false)]
    [InlineData("/fxrecord.xml/%20usd%20/%20eur%20/2026-12-01", true)]
    public async Task FxReadsArePublicAndReturnTheStoredPairAndDate(string route, bool asXml)
    {
        await using var api = await TestApi.StartAsync();
        await api.SeedRecordsAsync();
        api.Client.DefaultRequestHeaders.Add("X-Test-Remote-IP", "203.0.113.10");

        var response = await api.Client.GetAsync(route);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        if (asXml)
        {
            Assert.Equal("application/xml", response.Content.Headers.ContentType?.MediaType);
            var xml = System.Xml.Linq.XDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal("FxRecord", xml.Root!.Name.LocalName);
            Assert.Equal("USD", xml.Root.Element("baseCurrency")?.Value);
            Assert.Equal("EUR", xml.Root.Element("quoteCurrency")?.Value);
            Assert.Equal("2026-12-01", xml.Root.Element("date")?.Value);
            Assert.Equal(0.92m, decimal.Parse(xml.Root.Element("rate")!.Value, System.Globalization.CultureInfo.InvariantCulture));
        }
        else
        {
            Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
            var json = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("USD", json.GetProperty("baseCurrency").GetString());
            Assert.Equal("EUR", json.GetProperty("quoteCurrency").GetString());
            Assert.Equal("2026-12-01", json.GetProperty("date").GetString());
            Assert.Equal(0.92m, json.GetProperty("rate").GetDecimal());
        }

        await using var scope = api.App.Services.CreateAsyncScope();
        Assert.Equal(3, await scope.ServiceProvider.GetRequiredService<PriceContext>().FxRecords.CountAsync());
    }

    [Theory]
    [InlineData("/fxrecord/USD/EUR/2026-12-03", HttpStatusCode.NotFound)]
    [InlineData("/fxrecord.xml/USD/EUR/2026-12-03", HttpStatusCode.NotFound)]
    [InlineData("/fxrecord/EUR/USD/2026-12-02", HttpStatusCode.NotFound)]
    [InlineData("/fxrecord.xml/EUR/USD/2026-12-02", HttpStatusCode.NotFound)]
    [InlineData("/fxrecord/US/EUR/2026-12-01", HttpStatusCode.BadRequest)]
    [InlineData("/fxrecord.xml/USD/EU1/2026-12-01", HttpStatusCode.BadRequest)]
    [InlineData("/fxrecord/USD/usd/2026-12-01", HttpStatusCode.BadRequest)]
    [InlineData("/fxrecord.xml/USD/usd/2026-12-01", HttpStatusCode.BadRequest)]
    [InlineData("/fxrecord/USD/EUR/invalid", HttpStatusCode.BadRequest)]
    [InlineData("/fxrecord.xml/USD/EUR/2026-02-30", HttpStatusCode.BadRequest)]
    public async Task FxReadsRejectInvalidRequestsAndReturnNotFoundForMissingStoredRates(string route, HttpStatusCode expected)
    {
        await using var api = await TestApi.StartAsync();
        await api.SeedRecordsAsync();
        Assert.Equal(expected, (await api.Client.GetAsync(route)).StatusCode);
    }

    [Theory]
    [InlineData("/fxrecords", false)]
    [InlineData("/fxrecords.xml", true)]
    public async Task AllFxReadsArePublicAndIncludeEveryPairAndDateInOrder(string route, bool asXml)
    {
        await using var api = await TestApi.StartAsync();
        await api.SeedRecordsAsync();
        api.Client.DefaultRequestHeaders.Add("X-Test-Remote-IP", "203.0.113.10");

        var response = await api.Client.GetAsync(route);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var expected = new[]
        {
            ("EUR", "USD", "2026-12-01", 1.08m),
            ("USD", "EUR", "2026-12-01", 0.92m),
            ("USD", "EUR", "2026-12-02", 0.93m)
        };

        if (asXml)
        {
            Assert.Equal("application/xml", response.Content.Headers.ContentType?.MediaType);
            var xml = System.Xml.Linq.XDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal("FxRecords", xml.Root!.Name.LocalName);
            var records = xml.Root.Elements("FxRecord").Select(record => (
                record.Element("baseCurrency")!.Value,
                record.Element("quoteCurrency")!.Value,
                record.Element("date")!.Value,
                decimal.Parse(record.Element("rate")!.Value, System.Globalization.CultureInfo.InvariantCulture)));
            Assert.Equal(expected, records);
        }
        else
        {
            Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
            var json = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(JsonValueKind.Array, json.ValueKind);
            var records = json.EnumerateArray().Select(record => (
                record.GetProperty("baseCurrency").GetString()!,
                record.GetProperty("quoteCurrency").GetString()!,
                record.GetProperty("date").GetString()!,
                record.GetProperty("rate").GetDecimal()));
            Assert.Equal(expected, records);
        }
    }

    [Theory]
    [InlineData("/fxrecords", false)]
    [InlineData("/fxrecords.xml", true)]
    public async Task AllFxReadsReturnAnEmptyCollectionWhenNoRatesExist(string route, bool asXml)
    {
        await using var api = await TestApi.StartAsync();
        var response = await api.Client.GetAsync(route);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        if (asXml)
        {
            var xml = System.Xml.Linq.XDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal("FxRecords", xml.Root!.Name.LocalName);
            Assert.Empty(xml.Root.Elements());
        }
        else
        {
            var json = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(JsonValueKind.Array, json.ValueKind);
            Assert.Equal(0, json.GetArrayLength());
        }
    }

    [Fact]
    public async Task MigrationClearsLegacyPricesPreservesInvestmentsAndSetsUsdDefault()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<PriceContext>().UseSqlite(connection).Options;
        await using var db = new PriceContext(options);
        await db.GetService<IMigrator>().MigrateAsync("20260422222246_Initial");
        await db.Database.ExecuteSqlRawAsync("INSERT INTO Investments (Symbol, Name, Discriminator) VALUES ('V3AA', 'Test fund', 'Investment')");
        await db.Database.ExecuteSqlRawAsync("INSERT INTO PriceRecords (symbol, date, price) VALUES ('V3AA', '2026-01-01', '100')");
        await db.Database.MigrateAsync();
        Assert.Empty(await db.PriceRecords.ToListAsync());
        Assert.Single(await db.Investments.ToListAsync());
        Assert.Empty(await db.FxRecords.ToListAsync());
        await db.Database.ExecuteSqlRawAsync("INSERT INTO PriceRecords (symbol, date, price) VALUES ('V3AA', '2026-12-01', '100')");
        Assert.Equal("USD", (await db.PriceRecords.SingleAsync()).currency);
        // Subsequent startups must keep records created after the migration.
        await db.Database.MigrateAsync();
        Assert.Single(await db.PriceRecords.ToListAsync());
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Theory]
    [InlineData("/pricerecord/V3AA/2026-12-01")]
    [InlineData("/prices/V3AA")]
    [InlineData("/pricerecord.xml/V3AA/2026-12-01")]
    [InlineData("/prices.xml/V3AA")]
    [InlineData("/nonnullprice.xml/V3AA/2026-12-01")]
    public async Task EveryPriceReadDefaultsToEurWithoutChangingStoredPrices(string route)
    {
        await using var api = await TestApi.StartAsync();
        await api.SeedRecordsAsync();
        var response = await api.Client.GetAsync(route);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        if (route.Contains(".xml"))
        {
            var xml = System.Xml.Linq.XDocument.Parse(body);
            Assert.All(xml.Descendants("currency"), element => Assert.Equal("EUR", element.Value));
            Assert.Equal(92m, decimal.Parse(xml.Descendants("price").First().Value, System.Globalization.CultureInfo.InvariantCulture));
        }
        else
        {
            var json = JsonSerializer.Deserialize<JsonElement>(body);
            var first = json.ValueKind == JsonValueKind.Array ? json[0] : json;
            Assert.Equal("EUR", first.GetProperty("currency").GetString());
            Assert.Equal(92m, first.GetProperty("price").GetDecimal());
            if (json.ValueKind == JsonValueKind.Array)
                Assert.Equal(93.93m, json[1].GetProperty("price").GetDecimal());
        }
        await using var scope = api.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PriceContext>();
        Assert.All(await db.PriceRecords.ToListAsync(), record => Assert.Equal("USD", record.currency));
        Assert.Equal(100m, (await db.PriceRecords.FindAsync("V3AA", new DateOnly(2026, 12, 1)))!.price);
    }

    [Theory]
    [InlineData("/pricerecord/V3AA/2026-12-01")]
    [InlineData("/prices/V3AA")]
    [InlineData("/pricerecord.xml/V3AA/2026-12-01")]
    [InlineData("/prices.xml/V3AA")]
    [InlineData("/nonnullprice.xml/V3AA/2026-12-01")]
    public async Task EveryPriceReadAcceptsADifferentCurrency(string route)
    {
        await using var api = await TestApi.StartAsync();
        await api.SeedRecordsAsync();
        var response = await api.Client.GetAsync(route + "?currency=usd");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        if (route.Contains(".xml"))
        {
            var xml = System.Xml.Linq.XDocument.Parse(body);
            Assert.All(xml.Descendants("currency"), element => Assert.Equal("USD", element.Value));
            Assert.Equal(100m, decimal.Parse(xml.Descendants("price").First().Value, System.Globalization.CultureInfo.InvariantCulture));
        }
        else
        {
            var json = JsonSerializer.Deserialize<JsonElement>(body);
            var first = json.ValueKind == JsonValueKind.Array ? json[0] : json;
            Assert.Equal("USD", first.GetProperty("currency").GetString());
            Assert.Equal(100m, first.GetProperty("price").GetDecimal());
        }
    }

    [Fact]
    public async Task RepricingCanUseAnInverseRateForARequestedCurrency()
    {
        await using var api = await TestApi.StartAsync();
        await api.SeedRecordsAsync();
        await using (var scope = api.App.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PriceContext>();
            db.FxRecords.Add(new FxRecord { baseCurrency = "GBP", quoteCurrency = "USD", date = new(2026, 12, 1), rate = 1.25m });
            await db.SaveChangesAsync();
        }
        var response = await api.Client.GetFromJsonAsync<JsonElement>("/pricerecord/V3AA/2026-12-01?currency=gbp");
        Assert.Equal("GBP", response.GetProperty("currency").GetString());
        Assert.Equal(80m, response.GetProperty("price").GetDecimal());
    }

    [Theory]
    [InlineData("/pricerecord/V3AA/2026-12-01?currency=US", HttpStatusCode.BadRequest)]
    [InlineData("/pricerecord/V3AA/2026-12-01?currency=", HttpStatusCode.BadRequest)]
    [InlineData("/pricerecord.xml/V3AA/2026-12-01?currency=US", HttpStatusCode.BadRequest)]
    [InlineData("/pricerecord/V3AA/2026-12-03", HttpStatusCode.NotFound)]
    [InlineData("/pricerecord/V3AA/2026-12-01?currency=GBP", HttpStatusCode.UnprocessableEntity)]
    [InlineData("/prices.xml/V3AA?currency=GBP", HttpStatusCode.UnprocessableEntity)]
    public async Task RepricingReportsInvalidCurrencyMissingPricesAndMissingFx(string route, HttpStatusCode expected)
    {
        await using var api = await TestApi.StartAsync();
        await api.SeedRecordsAsync();
        Assert.Equal(expected, (await api.Client.GetAsync(route)).StatusCode);
    }

    [Fact]
    public async Task MissingFxForOneDateFailsTheListInsteadOfReturningMixedCurrencies()
    {
        await using var api = await TestApi.StartAsync();
        await api.SeedRecordsAsync();
        await api.Client.DeleteAsync("/fxrecord/USD/EUR/2026-12-02");
        var response = await api.Client.GetAsync("/prices/V3AA");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Contains("2026-12-02", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/pricerecord/V3AA/2026-12-01?currency=USD", "1.00")]
    [InlineData("/prices/V3AA?currency=USD", "1.00")]
    [InlineData("/pricerecord.xml/V3AA/2026-12-01?currency=USD", "1.00")]
    [InlineData("/prices.xml/V3AA?currency=USD", "1.00")]
    [InlineData("/nonnullprice.xml/V3AA/2026-12-01?currency=USD", "1.00")]
    [InlineData("/pricerecord/V3AA/2026-12-01", "1.51")]
    [InlineData("/prices/V3AA", "1.51")]
    [InlineData("/pricerecord.xml/V3AA/2026-12-01", "1.51")]
    [InlineData("/prices.xml/V3AA", "1.51")]
    [InlineData("/nonnullprice.xml/V3AA/2026-12-01", "1.51")]
    public async Task AllPriceReadsRoundOnlyAfterConversionAndAlwaysIncludeTwoDecimals(string route, string expected)
    {
        await using var api = await TestApi.StartAsync();
        await using (var scope = api.App.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PriceContext>();
            db.PriceRecords.Add(new MinimalPriceRec { symbol = "V3AA", date = new(2026, 12, 1), price = 1.004m });
            db.FxRecords.Add(new FxRecord { baseCurrency = "USD", quoteCurrency = "EUR", date = new(2026, 12, 1), rate = 1.5m });
            await db.SaveChangesAsync();
        }

        var response = await api.Client.GetAsync(route);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        if (route.Contains(".xml"))
        {
            var xml = System.Xml.Linq.XDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal(expected, xml.Descendants("price").Single().Value);
        }
        else
        {
            var json = await response.Content.ReadFromJsonAsync<JsonElement>();
            var record = json.ValueKind == JsonValueKind.Array ? json[0] : json;
            var price = record.GetProperty("price");
            Assert.Equal(JsonValueKind.Number, price.ValueKind);
            Assert.Equal(expected, price.GetRawText());
        }

        await using var verifyScope = api.App.Services.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<PriceContext>();
        Assert.Equal(1.004m, (await verifyDb.PriceRecords.SingleAsync()).price);
        Assert.Equal(1.5m, (await verifyDb.FxRecords.SingleAsync()).rate);
    }

    [Theory]
    [InlineData("1.005", "1.01")]
    [InlineData("1.004", "1.00")]
    [InlineData("1.999", "2.00")]
    public async Task PriceSubmissionResponsesRoundWithoutLosingStoredPrecision(string submittedPrice, string expected)
    {
        await using var api = await TestApi.StartAsync();
        var price = decimal.Parse(submittedPrice, System.Globalization.CultureInfo.InvariantCulture);
        var payload = new { symbol = "V3AA", date = "2026-12-01", price };
        var created = await api.Client.PostAsJsonAsync("/addpricerecord", payload);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var json = await created.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(expected, json.GetProperty("price").GetRawText());

        // Duplicate submissions return the same rounded representation.
        var updated = await api.Client.PostAsJsonAsync("/addpricerecord", payload);
        Assert.Equal(HttpStatusCode.Conflict, updated.StatusCode);
        var updatedJson = await updated.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(expected, updatedJson.GetProperty("price").GetRawText());

        await using var scope = api.App.Services.CreateAsyncScope();
        Assert.Equal(price, (await scope.ServiceProvider.GetRequiredService<PriceContext>().PriceRecords.SingleAsync()).price);
    }

    [Fact]
    public async Task PricesConvertedWithInverseFxRatesRoundToTwoDecimals()
    {
        await using var api = await TestApi.StartAsync();
        await using (var scope = api.App.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PriceContext>();
            db.PriceRecords.Add(new MinimalPriceRec { symbol = "V3AA", date = new(2026, 12, 1), price = 10m });
            db.FxRecords.Add(new FxRecord { baseCurrency = "EUR", quoteCurrency = "USD", date = new(2026, 12, 1), rate = 3m });
            await db.SaveChangesAsync();
        }

        var json = await api.Client.GetFromJsonAsync<JsonElement>("/pricerecord/V3AA/2026-12-01");
        Assert.Equal("3.33", json.GetProperty("price").GetRawText());
        var xml = System.Xml.Linq.XDocument.Parse(await api.Client.GetStringAsync("/pricerecord.xml/V3AA/2026-12-01"));
        Assert.Equal("3.33", xml.Root!.Element("price")?.Value);
    }

    private sealed class TestApi(WebApplication app, SqliteConnection connection, HttpClient client) : IAsyncDisposable
    {
        public WebApplication App { get; } = app;
        public HttpClient Client { get; } = client;

        public static async Task<TestApi> StartAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            builder.Services.AddDbContext<PriceContext>(options => options.UseSqlite(connection));
            builder.Services.AddScoped<IPriceRecordQueryService, PriceRecordQueryService>();
            builder.Services.AddScoped<IInvestmentCommandService, InvestmentCommandService>();
            var app = builder.Build();
            // Confined to this test host; production trusts the socket peer.
            app.Use(async (context, next) =>
            {
                if (context.Request.Headers.TryGetValue("X-Test-Remote-IP", out var remoteIp))
                    context.Connection.RemoteIpAddress = IPAddress.Parse(remoteIp.ToString());
                await next(context);
            });
            app.MapLocalOnlyEndpoints();
            app.MapRemoteEndpoints();
            await using (var scope = app.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<PriceContext>();
                await db.Database.MigrateAsync();
                db.Investments.Add(new Investment { Symbol = "V3AA", Name = "Test fund" });
                await db.SaveChangesAsync();
            }
            await app.StartAsync();
            var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
            return new TestApi(app, connection, new HttpClient { BaseAddress = new Uri(address) });
        }

        public async Task SeedRecordsAsync()
        {
            await using var scope = App.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PriceContext>();
            db.PriceRecords.AddRange(
                new MinimalPriceRec { symbol = "V3AA", date = new(2026, 12, 1), price = 100m },
                new MinimalPriceRec { symbol = "V3AA", date = new(2026, 12, 2), price = 101m });
            db.FxRecords.AddRange(
                new FxRecord { baseCurrency = "USD", quoteCurrency = "EUR", date = new(2026, 12, 1), rate = 0.92m },
                new FxRecord { baseCurrency = "USD", quoteCurrency = "EUR", date = new(2026, 12, 2), rate = 0.93m },
                new FxRecord { baseCurrency = "EUR", quoteCurrency = "USD", date = new(2026, 12, 1), rate = 1.08m });
            await db.SaveChangesAsync();
        }

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await App.DisposeAsync();
            await connection.DisposeAsync();
        }
    }
}
