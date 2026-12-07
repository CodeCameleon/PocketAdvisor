"""A stand-in for the Resend API, used only by the integration tests (README section 2.8).

The API container sends its emails here instead of to Resend (Resend:ApiUrl), so the tests
can run the registration, email verification and password reset flows against the built
image without a Resend key and without sending real emails.

Endpoints:
  POST /emails              Accepts an email like the Resend API does, records it and returns its id.
  GET  /test/emails?to=...  Returns the recorded emails of one recipient, oldest first (for the tests).
  GET  /health              Returns 200, for the Compose health check.

Only the Python standard library is used. The emails are kept
in memory, so they are gone when the container stops.
"""

import json
import sys
import threading
import uuid
from datetime import datetime, timezone
from http import HTTPStatus
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import parse_qs, urlsplit

DEFAULT_PORT = 8025

# Larger request bodies are rejected; a real email of the application is a few hundred bytes.
MAX_BODY_SIZE = 1_000_000


class Mailbox:
    """The recorded emails, shared by the request threads."""

    def __init__(self):
        self._lock = threading.Lock()
        self._emails = []

    def add(self, email):
        with self._lock:
            self._emails.append(email)

    def for_recipient(self, address):
        address = address.strip().lower()
        with self._lock:
            return [e for e in self._emails if address in e["to"]]


def get_recipients(message):
    """Returns the lower-case recipients of a Resend message.

    "to" is a string or a list, an item of the list is accepted as a string or as an object
    with an "email" field, so the stub does not depend on how the SDK serializes addresses.
    """
    to = message.get("to")
    if not isinstance(to, list):
        to = [to]
    recipients = []
    for item in to:
        address = item.get("email") if isinstance(item, dict) else item
        if isinstance(address, str) and address.strip():
            recipients.append(address.strip().lower())
    return recipients


class BodyTooLarge(Exception):
    pass


class ResendStubHandler(BaseHTTPRequestHandler):
    protocol_version = "HTTP/1.1"
    mailbox = Mailbox()

    def do_GET(self):
        url = urlsplit(self.path)

        if url.path == "/health":
            self._send_json(HTTPStatus.OK, {"status": "Healthy"})
        elif url.path == "/test/emails":
            address = parse_qs(url.query).get("to", [""])[0]
            if not address.strip():
                self._send_json(HTTPStatus.BAD_REQUEST, {"message": "The 'to' query parameter is required."})
            else:
                self._send_json(HTTPStatus.OK, self.mailbox.for_recipient(address))
        else:
            self._send_json(HTTPStatus.NOT_FOUND, {"message": "Not found."})

    def do_POST(self):
        if urlsplit(self.path).path.rstrip("/") != "/emails":
            self._send_json(HTTPStatus.NOT_FOUND, {"message": "Not found."})
            return

        try:
            message = json.loads(self._read_body())
        except BodyTooLarge:
            # The rest of the body was not read, so the connection cannot be reused.
            self.close_connection = True
            self._send_json(HTTPStatus.REQUEST_ENTITY_TOO_LARGE, {"message": "The body is too large."})
            return
        except (ValueError, UnicodeDecodeError):
            self.close_connection = True
            self._send_json(HTTPStatus.BAD_REQUEST, {"message": "The body is not valid JSON."})
            return

        recipients = get_recipients(message) if isinstance(message, dict) else []
        if not recipients:
            self._send_json(HTTPStatus.UNPROCESSABLE_ENTITY, {"message": "The email has no recipient."})
            return

        email_id = str(uuid.uuid4())
        self.mailbox.add({
            "id": email_id,
            "to": recipients,
            "received_at": datetime.now(timezone.utc).isoformat(),
            "message": message,
        })
        self._send_json(HTTPStatus.OK, {"id": email_id})

    def _read_body(self):
        """Reads the request body, sent either with a Content-Length or in chunks."""
        if "chunked" in self.headers.get("Transfer-Encoding", "").lower():
            body = bytearray()
            while True:
                size = int(self.rfile.readline().split(b";")[0].strip(), 16)
                if size == 0:
                    # Skips the optional trailer headers up to the closing empty line.
                    while self.rfile.readline() not in (b"\r\n", b"\n", b""):
                        pass
                    break
                if len(body) + size > MAX_BODY_SIZE:
                    raise BodyTooLarge()
                body += self.rfile.read(size)
                self.rfile.readline()
            return bytes(body).decode("utf-8")

        length = int(self.headers.get("Content-Length") or 0)
        if length > MAX_BODY_SIZE:
            raise BodyTooLarge()
        return self.rfile.read(length).decode("utf-8")

    def _send_json(self, status, value):
        body = json.dumps(value).encode("utf-8")
        self.send_response(status)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)


def main():
    port = int(sys.argv[1]) if len(sys.argv) > 1 else DEFAULT_PORT
    server = ThreadingHTTPServer(("0.0.0.0", port), ResendStubHandler)
    print(f"Resend stub listening on port {port}", flush=True)
    server.serve_forever()


if __name__ == "__main__":
    main()
