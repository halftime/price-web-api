# price-web-api

Because [googlefinance()](https://support.google.com/docs/answer/3093281?hl=en) keeps breaking my spreadsheets.

## Features

- Local-network endpoints to add investments, submit daily prices and FX rates, and delete individual price or FX records.
- Public JSON and XML price and FX reads for spreadsheets, including [IMPORTXML](https://support.google.com/docs/answer/3093342).
- Stored prices include a currency, which defaults to USD on submission; price reads default to EUR and accept another requested currency.
- SQLite storage with automatic EF Core migrations and Docker support.

## Running

Run `dotnet run --no-launch-profile`, or use the supplied Docker Compose configuration. The API listens on HTTP port 8080, and HTTPS port 8081 when `/app/certs/cloudflare.pfx` is available. Docker stores the database at `/data/pricewebapi/prices.db` in the data volume.

**Currency/FX upgrade:** the `CurrencyAndFxRecords` migration permanently removes all existing price records on the first startup after this upgrade, as requested. Investment definitions are retained. The migration adds the non-null `currency` column with a USD default and the FX records table. Resubmit historical prices after upgrading; subsequent startups retain them.

## Public GET API

Use `http://localhost:8080` as the base URL. Dates use `yyyy-MM-dd`.

| Function | Endpoint |
| --- | --- |
| List funds and metals | `/investments` |
| Investment details by ticker | `/investment/{ticker}` |
| Investment details in XML | `/info.xml/{ticker}` |
| All prices for a ticker | `/prices/{ticker}` |
| All prices in XML | `/prices.xml/{ticker}` |
| One daily price | `/pricerecord/{ticker}/{date}` |
| One daily price in XML | `/pricerecord.xml/{ticker}/{date}` |
| One daily price in XML (same exact-date lookup) | `/nonnullprice.xml/{ticker}/{date}` |
| One daily FX rate | `/fxrecord/{baseCurrency}/{quoteCurrency}/{date}` |
| One daily FX rate in XML | `/fxrecord.xml/{baseCurrency}/{quoteCurrency}/{date}` |
| All stored FX records | `/fxrecords` |
| All stored FX records in XML | `/fxrecords.xml` |

Price responses include `symbol`, `price`, `currency`, and `date`. **Omit the `currency` query parameter to receive the price in EUR.** Missing price records still return `404 Not Found`; the API does not invent a price or substitute a different date. Ticker lookups are case-insensitive. Currency does not change the price record key: there is one stored record per ticker and date.

Prices in JSON and XML responses are rounded to two decimal places, including submission responses and converted prices. Halfway values round away from zero (for example, `1.005` becomes `1.01`), and trailing zeros are included (`1.00`). JSON prices remain numbers. Stored prices and FX rates retain their precision; rounding happens only when writing a price to a response.

### Fetch a fund repriced in another currency

All five price routes above accept an optional `?currency=XXX` query parameter. This selects the currency of the returned price and leaves the stored record unchanged:

```http
# EUR is the default when currency is omitted
GET /pricerecord/V3AA/2026-12-01

# Explicit EUR request (same result)
GET /pricerecord/V3AA/2026-12-01?currency=EUR

# Reprice the fund's daily price in GBP
GET /pricerecord/V3AA/2026-12-01?currency=GBP

# Fetch in USD, matching a price stored in USD
GET /pricerecord/V3AA/2026-12-01?currency=USD

# Reprice a fund's full price history in GBP, as JSON or XML
GET /prices/V3AA?currency=GBP
GET /prices.xml/V3AA?currency=GBP

# One repriced price in XML
GET /pricerecord.xml/V3AA/2026-12-01?currency=GBP
```

For example, a stored price of `100 USD` with a same-date `USD/EUR` rate of `0.92` is returned by a request without a currency parameter as:

```json
{
  "symbol": "V3AA",
  "price": 92.00,
  "currency": "EUR",
  "date": "2026-12-01"
}
```

Submit the necessary FX rates through `/addfxrecord` first. The API multiplies by a direct rate (`USD/GBP` when converting USD to GBP), or divides by the reverse rate (`GBP/USD`) if no direct rate exists. A direct rate takes precedence when both exist. The FX date must match each price record's date exactly; there is no fallback to older rates or conversion through an intermediate currency. When the stored and requested currencies match, no FX rate is needed. Conversion uses the full stored decimal precision and rounds the final returned price to two decimal places.

An invalid requested currency returns `400 Bad Request`. A price that exists but cannot be converted because its FX rate is missing returns `422 Unprocessable Entity` with the missing pair and date. A history request also returns `422` if any record cannot be converted, so responses never mix requested and unconverted currencies. A converted value outside the supported decimal range also returns `422`.

### Google Sheets

With a ticker such as `V3AA` in `TICKERCELL` and a date in `DATECELL`:

```text
=IMPORTXML("http://ignc.dev:8080/pricerecord.xml/" & TICKERCELL & "/" & TEXT(DATECELL;"YYYY-MM-DD");"/PriceRecord/price";"en_US")
```

Use `/PriceRecord/currency` to retrieve the currency. XML decimals use a dot as the decimal separator.

The formula above returns EUR by default. To request another currency, append the query parameter to the URL:

```text
=IMPORTXML("http://ignc.dev:8080/pricerecord.xml/" & TICKERCELL & "/" & TEXT(DATECELL;"YYYY-MM-DD") & "?currency=GBP";"/PriceRecord/price";"en_US")
```

### Fetch FX rates

List all stored FX records across all currency pairs and dates:

```http
GET /fxrecords
GET /fxrecords.xml
```

Both endpoints are public and return `200 OK`, ordered by base currency, quote currency, then date ascending. JSON returns an array; XML uses a `FxRecords` root containing `FxRecord` elements, with rates at `/FxRecords/FxRecord/rate`. An empty database returns `[]` or an empty `FxRecords` element.

FX reads are public and return the stored record for an explicit currency pair and date:

```http
GET /fxrecord/USD/EUR/2026-12-01
GET /fxrecord.xml/USD/EUR/2026-12-01
```

The JSON response includes `baseCurrency`, `quoteCurrency`, `date`, and `rate`. The XML response uses the `FxRecord` root with the same fields, including an ISO date:

```xml
<FxRecord>
  <baseCurrency>USD</baseCurrency>
  <quoteCurrency>EUR</quoteCurrency>
  <date>2026-12-01</date>
  <rate>0.92</rate>
</FxRecord>
```

This illustrative rate means `1 USD = 0.92 EUR`. Currency codes are case-insensitive and whitespace is trimmed. The pair's direction and date must match a stored record: these reads do not calculate inverse rates or substitute an older date. A missing record returns `404 Not Found`; malformed currency pairs, identical currencies, or invalid dates return `400 Bad Request`.

To import a daily FX rate into Google Sheets:

```text
=IMPORTXML("http://ignc.dev:8080/fxrecord.xml/USD/EUR/" & TEXT(DATECELL;"YYYY-MM-DD");"/FxRecord/rate";"en_US")
```

## Local-network write API

All POST and DELETE routes below use `LocalNetworkOnlyFilter`. The socket peer must be loopback (`127.0.0.1` or `::1`) or in one of these existing allowed subnets: `192.168.0.0/24`, `192.168.1.0/24`, `192.168.129.0/24`, `172.17.0.0/24`, or `172.18.0.0/24`. IPv4-mapped IPv6 addresses are supported. Other peers receive `403 Forbidden`; an unavailable peer address receives `400 Bad Request`. Forwarded client-IP headers are not used by the filter.

Deployments must preserve the client peer address or restrict these write routes at the proxy: a reverse proxy connecting from an allowed subnet is treated as local.

| Function | Method | Endpoint |
| --- | --- | --- |
| Add a fund | POST | `/addfund` |
| Add a precious metal | POST | `/addmetal` |
| Submit a daily price | POST | `/addpricerecord` |
| Submit a daily FX rate | POST | `/addfxrecord` |
| Delete one daily price | DELETE | `/pricerecord/{ticker}/{date}` |
| Delete one daily FX rate | DELETE | `/fxrecord/{baseCurrency}/{quoteCurrency}/{date}` |

### Submit prices

Create the investment first using `/addfund` or `/addmetal`, then submit JSON:

```http
POST /addpricerecord
Content-Type: application/json

{
  "symbol": "V3AA",
  "price": 105.25,
  "currency": "USD",
  "date": "2026-12-01"
}
```

`currency` defaults to `USD` when omitted. Explicit null, blank, or malformed currencies are rejected. Codes must contain three ASCII letters; surrounding whitespace is removed and letters are uppercased (for example, `" eur "` becomes `"EUR"`). Validation checks the code format, not membership in a currency registry. Price must be positive, the date must be valid, and the symbol must name an existing investment.

A new record returns `201 Created`. For compatibility with the existing API, resubmitting the same ticker/date **updates both price and currency and returns `409 Conflict`** with the updated record. Omitting currency on a resubmission sets it to USD. Validation errors return `400 Bad Request`.

### Submit FX rates

```http
POST /addfxrecord
Content-Type: application/json

{
  "baseCurrency": "USD",
  "quoteCurrency": "EUR",
  "date": "2026-12-01",
  "rate": 0.92
}
```

This illustrative rate means **1 USD = 0.92 EUR**. Both currencies, date, and rate are required. Currency codes follow the normalization rules above and must differ; rate must be positive. No investment definition is needed for an FX pair. Rates are stored as decimals without application rounding.

The key is `(baseCurrency, quoteCurrency, date)`. A new record returns `201 Created`; resubmitting the same key replaces its rate and returns `200 OK`. Reverse pairs and other dates are separate records; reciprocal rates are not generated. Invalid payloads return `400 Bad Request`; a conflicting database write returns `409 Conflict` and can be retried. Retrieve submitted records through the public FX GET routes above.

### Delete records

```http
DELETE /pricerecord/V3AA/2026-12-01
```

```http
DELETE /fxrecord/USD/EUR/2026-12-01
```

Each request deletes only the specified ticker/date or currency pair/date. Tickers and currencies are case-insensitive. Success returns `204 No Content`; a missing record returns `404 Not Found`, including a repeated deletion. Invalid dates or malformed FX currency pairs return `400 Bad Request`. Investments, other dates, and reverse FX pairs are retained.

Executable examples are in [price-web-api.http](./price-web-api.http). See also the [Python integration](https://github.com/halftime/price-fetcher-py).

## Tests

```sh
dotnet test tests/price-web-api.Tests/price-web-api.Tests.csproj
```

Tests run against isolated in-memory SQLite databases and a local HTTP test host. They cover migration of an existing database, USD submission defaults, EUR read defaults, JSON/XML conversion into other currencies, direct and inverse FX rates, missing conversion rates, public JSON/XML FX reads, FX validation and updates, scoped deletions, and the network restrictions on both DELETE routes.
