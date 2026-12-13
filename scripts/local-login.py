#!/usr/bin/env python3
"""Local Keycloak authorization-code + PKCE client and isolated smoke test."""
import argparse
import base64
import hashlib
import hmac
import http.client
import http.cookiejar
import http.server
import json
import os
import secrets
import time
import urllib.error
import urllib.parse
import urllib.request
import webbrowser
from html.parser import HTMLParser

CLIENT = "maskyr-local-client"
CALLBACK = "http://127.0.0.1:8765/callback"
ISSUER = f"http://127.0.0.1:{int(os.getenv('MASKYR_IDENTITY_PORT', '8081'))}/realms/maskyr"
API = f"http://127.0.0.1:{int(os.getenv('MASKYR_API_PORT', '8080'))}"
ORIGIN = urllib.parse.urlsplit(ISSUER).netloc

def require(condition, message):
    if not condition:
        raise RuntimeError(message)

def local_url(url):
    parts = urllib.parse.urlsplit(url)
    return parts.scheme == "http" and parts.netloc == ORIGIN and not parts.username

class LocalRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        if newurl.split("?", 1)[0] == CALLBACK:
            return None
        require(local_url(newurl), "Unexpected redirect outside the local provider.")
        return super().redirect_request(req, fp, code, msg, headers, newurl)

class LoginForm(HTMLParser):
    def __init__(self):
        super().__init__()
        self.action = None

    def handle_starttag(self, tag, attrs):
        values = dict(attrs)
        if tag == "form" and values.get("id") == "kc-form-login":
            self.action = values.get("action")

class LocalCookiePolicy(http.cookiejar.DefaultCookiePolicy):
    # Keycloak may mark authentication-session cookies Secure even in local HTTP
    # development. Only allow the exception for our exact loopback provider.
    def return_ok_secure(self, cookie, request):
        if cookie.secure and local_url(request.full_url):
            return True
        return super().return_ok_secure(cookie, request)

def opener():
    return urllib.request.build_opener(urllib.request.ProxyHandler({}), LocalRedirect(),
        urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar(policy=LocalCookiePolicy())))

def post_form(url, values):
    return urllib.request.Request(url, data=urllib.parse.urlencode(values).encode(),
        headers={"Content-Type": "application/x-www-form-urlencoded"}, method="POST")

def wait_provider():
    deadline = time.monotonic() + 180
    while time.monotonic() < deadline:
        try:
            with opener().open(ISSUER + "/.well-known/openid-configuration", timeout=5) as response:
                discovery = json.load(response)
            require(discovery.get("issuer") == ISSUER, "OIDC discovery returned unexpected issuer.")
            return
        except (urllib.error.URLError, OSError, http.client.HTTPException):
            time.sleep(2)
    raise RuntimeError("Local identity provider did not become ready.")

def authorize(headless_user=None):
    state = secrets.token_urlsafe(32)
    verifier = secrets.token_urlsafe(48)
    challenge = base64.urlsafe_b64encode(hashlib.sha256(verifier.encode()).digest()).decode().rstrip("=")
    url = ISSUER + "/protocol/openid-connect/auth?" + urllib.parse.urlencode({
        "client_id": CLIENT, "redirect_uri": CALLBACK, "response_type": "code",
        "scope": "openid", "state": state, "code_challenge": challenge, "code_challenge_method": "S256",
        "prompt": "login",
    })

    def callback_code(location):
        require(location.split("?", 1)[0] == CALLBACK, "Unexpected callback destination.")
        fields = urllib.parse.parse_qs(urllib.parse.urlsplit(location).query)
        require(len(fields.get("state", [])) == 1 and hmac.compare_digest(fields["state"][0], state),
            "OAuth state validation failed.")
        require(fields.get("iss", [ISSUER]) == [ISSUER], "Unexpected callback issuer.")
        require("error" not in fields and len(fields.get("code", [])) == 1, "Authorization failed or was cancelled.")
        return fields["code"][0]

    if headless_user:
        username, password = headless_user
        session = opener()
        with session.open(url, timeout=15) as response:
            parser = LoginForm()
            parser.feed(response.read().decode())
            action = urllib.parse.urljoin(response.geturl(), parser.action or "")
        require(parser.action and local_url(action), "Expected local Keycloak login form.")
        try:
            with session.open(post_form(action, {"username": username, "password": password, "credentialId": ""}), timeout=20):
                raise RuntimeError("Local login did not redirect to callback.")
        except urllib.error.HTTPError as error:
            require(error.code in (302, 303), "Unexpected login response.")
            return callback_code(error.headers.get("Location", "")), verifier

    received = {}
    class Callback(http.server.BaseHTTPRequestHandler):
        def log_message(self, *_):
            pass

        def do_GET(self):
            if urllib.parse.urlsplit(self.path).path != "/callback":
                self.send_error(404)
                return
            try:
                received["code"] = callback_code("http://127.0.0.1:8765" + self.path)
                self.send_response(200)
                message = b"Maskyr: login received. You can close this tab."
            except RuntimeError as error:
                received["error"] = str(error)
                self.send_response(400)
                message = b"Maskyr: login failed or cancelled."
            self.send_header("Content-Type", "text/plain; charset=utf-8")
            self.end_headers()
            self.wfile.write(message)

    with http.server.HTTPServer(("127.0.0.1", 8765), Callback) as server:
        server.timeout = 1
        if not webbrowser.open(url):
            print("Open this local authorization URL in your browser:", url)
        deadline = time.monotonic() + 180
        while not received and time.monotonic() < deadline:
            server.handle_request()
    require("code" in received, received.get("error", "Local login timed out."))
    return received["code"], verifier

def exchange(code, verifier):
    request = post_form(ISSUER + "/protocol/openid-connect/token", {
        "grant_type": "authorization_code", "client_id": CLIENT,
        "redirect_uri": CALLBACK, "code": code, "code_verifier": verifier,
    })
    with opener().open(request, timeout=15) as response:
        return json.load(response)

def player(token, expected=200):
    request = urllib.request.Request(API + "/api/players/me", method="POST",
        headers={"Authorization": "Bearer " + token}, data=b"")
    # The API is a different loopback origin; do not follow redirects with bearer tokens.
    class NoRedirect(urllib.request.HTTPRedirectHandler):
        def redirect_request(self, *args, **kwargs):
            return None
    client = urllib.request.build_opener(urllib.request.ProxyHandler({}), NoRedirect())
    try:
        with client.open(request, timeout=20) as response:
            require(response.status == expected, "Unexpected API response status.")
            return json.load(response)
    except urllib.error.HTTPError as error:
        require(error.code == expected, f"Expected HTTP {expected}, got {error.code}.")
        return None

def smoke():
    # Only the disposable realm fixtures are used. No real user credentials or tokens printed.
    first_user = ("player-one", "Maskyr-Local-One-Only!")
    second_user = ("player-two", "Maskyr-Local-Two-Only!")
    code, verifier = authorize(first_user)
    try:
        exchange(code, secrets.token_urlsafe(48))
        raise RuntimeError("Provider incorrectly accepted an invalid PKCE verifier.")
    except urllib.error.HTTPError as error:
        require(error.code == 400, "Invalid PKCE must fail with HTTP 400.")
    first = exchange(*authorize(first_user))
    second = exchange(*authorize(first_user))
    other = exchange(*authorize(second_user))
    a = player(first["access_token"])
    b = player(second["access_token"])
    c = player(other["access_token"])
    require(a["id"] == b["id"] and a["id"] != c["id"], "Player identity persistence failed.")
    player(first["id_token"], expected=401)
    print("Local OIDC smoke passed: PKCE rejection, access-token login, stable identity, distinct players and ID-token rejection.")

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--smoke", action="store_true", help="Use only the disposable local realm fixtures.")
    args = parser.parse_args()
    wait_provider()
    if args.smoke:
        smoke()
    else:
        tokens = exchange(*authorize())
        profile = player(tokens["access_token"])
        print("Signed in as Maskyr player:", profile["id"])
        # Token stays in process memory; not printed, persisted or passed via shell arguments.

if __name__ == "__main__":
    main()
