"""A stand-in for the Frankfurter exchange rate API, used only by the integration tests (README section 2.8).

The API container fetches its exchange rates here instead of from Frankfurter (ExchangeRates:ApiUrl),
so the tests do not depend on the network, and the rates, so the expected balances, are known.

Endpoints:
  GET /v1/<start>..[<end>]?base=EUR  The time series of the euro rates, like the Frankfurter API (version 1).
  GET /health                        Returns 200, for the Compose health check.

The same fixed rates are returned for every weekday, because the European Central Bank publishes no
rates on weekends. Only the Python standard library is used.
"""

import json
import re
import sys
from datetime import date, datetime, timedelta, timezone
from http import HTTPStatus
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import parse_qs, urlsplit

DEFAULT_PORT = 8026

# One euro is worth this many units of each currency. The tests use the same values (TestExchangeRates.cs).
EURO_RATES = {
    "GBP": 0.8,
    "HUF": 400.0,
    "USD": 1.25,
}

TIME_SERIES_PATH = re.compile(r"^/v1/(\d{4}-\d{2}-\d{2})\.\.(\d{4}-\d{2}-\d{2})?$")


def weekdays(start, end):
    """Returns the weekdays from start to end, both included."""
    day = start
    while day <= end:
        if day.weekday() < 5:
            yield day
        day += timedelta(days=1)


class ExchangeRateStubHandler(BaseHTTPRequestHandler):
    protocol_version = "HTTP/1.1"

    def do_GET(self):
        url = urlsplit(self.path)

        if url.path == "/health":
            self._send_json(HTTPStatus.OK, {"status": "Healthy"})
            return

        match = TIME_SERIES_PATH.match(url.path)
        if match is None:
            self._send_json(HTTPStatus.NOT_FOUND, {"message": "Not found."})
            return

        base = parse_qs(url.query).get("base", ["EUR"])[0].upper()
        if base != "EUR":
            self._send_json(HTTPStatus.UNPROCESSABLE_ENTITY, {"message": "The stub only knows the euro rates."})
            return

        try:
            start = date.fromisoformat(match.group(1))
            today = datetime.now(timezone.utc).date()
            end = min(date.fromisoformat(match.group(2)), today) if match.group(2) else today
        except ValueError:
            self._send_json(HTTPStatus.UNPROCESSABLE_ENTITY, {"message": "Invalid date."})
            return

        days = list(weekdays(start, end))
        self._send_json(HTTPStatus.OK, {
            "amount": 1.0,
            "base": "EUR",
            "start_date": (days[0] if days else start).isoformat(),
            "end_date": (days[-1] if days else end).isoformat(),
            "rates": {day.isoformat(): EURO_RATES for day in days},
        })

    def _send_json(self, status, value):
        body = json.dumps(value).encode("utf-8")
        self.send_response(status)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)


def main():
    port = int(sys.argv[1]) if len(sys.argv) > 1 else DEFAULT_PORT
    server = ThreadingHTTPServer(("0.0.0.0", port), ExchangeRateStubHandler)
    print(f"Exchange rate stub listening on port {port}", flush=True)
    server.serve_forever()


if __name__ == "__main__":
    main()
