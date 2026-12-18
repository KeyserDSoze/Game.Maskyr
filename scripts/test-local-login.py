import http.cookiejar
import importlib.util
import pathlib
import unittest
import urllib.request

spec = importlib.util.spec_from_file_location("local_login", pathlib.Path(__file__).with_name("local-login.py"))
login = importlib.util.module_from_spec(spec)
spec.loader.exec_module(login)

class CookiePolicyTests(unittest.TestCase):
    def test_secure_cookie_only_allowed_for_configured_local_origin(self):
        policy = login.LocalCookiePolicy()
        cookie = http.cookiejar.Cookie(0, "test", "value", None, False, "127.0.0.1",
            False, False, "/", True, True, None, True, None, None, {}, False)
        self.assertTrue(policy.return_ok_secure(cookie, urllib.request.Request(login.ISSUER)))
        self.assertFalse(policy.return_ok_secure(cookie, urllib.request.Request("http://example.test/")))
        self.assertFalse(policy.return_ok_secure(cookie, urllib.request.Request("http://127.0.0.1:1/")))

if __name__ == "__main__":
    unittest.main()
