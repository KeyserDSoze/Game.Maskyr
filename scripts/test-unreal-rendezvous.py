#!/usr/bin/env python3
"""Portable readiness broker tests: no Unreal, backend or real credentials."""
import importlib.util
import pathlib
import unittest
import urllib.request
import urllib.error
import json

spec=importlib.util.spec_from_file_location("rendezvous",pathlib.Path(__file__).with_name("unreal-rendezvous.py"))
module=importlib.util.module_from_spec(spec)
spec.loader.exec_module(module)

class RendezvousTests(unittest.TestCase):
    def test_wait_then_deliver_only_own_ticket_once(self):
        state=module.Rendezvous()
        keys=state.keys
        self.assertEqual(len(set(keys)),4)
        self.assertEqual(state.claim("x"*64),(403,None))
        self.assertFalse(state.ready())
        for key in keys:
            self.assertEqual(state.claim(key),(202,None))
            self.assertEqual(state.ready_count(),len(set(keys[:keys.index(key)+1])))
        self.assertTrue(state.ready())
        payloads=[{"matchId":"match","token":str(i)*64} for i in range(4)]
        state.publish(payloads)
        for i,key in enumerate(keys):
            self.assertEqual(state.claim(key),(200,payloads[i]))
            self.assertEqual(state.claim(key),(410,None))
        with self.assertRaises(RuntimeError):
            state.publish(payloads)

    def test_publish_requires_all_ready_and_cancel_revokes(self):
        state=module.Rendezvous()
        with self.assertRaises(RuntimeError):
            state.publish([{}]*4)
        state.claim(state.keys[0])
        state.cancel()
        self.assertEqual(state.claim(state.keys[0]),(410,None))
        self.assertFalse(state.ready())

    def test_real_loopback_http_is_no_store_and_rejects_bad_routes(self):
        state=module.Rendezvous()
        with module.serve(state) as port:
            url=f"http://127.0.0.1:{port}/ready"
            req=urllib.request.Request(url,method="POST",data=b"",headers={"Authorization":"Bearer "+state.keys[0]})
            with urllib.request.urlopen(req,timeout=3) as reply:
                self.assertEqual(reply.status,202)
                self.assertEqual(reply.headers["Cache-Control"],"no-store")
            with self.assertRaises(urllib.error.HTTPError) as err:
                urllib.request.urlopen(url,timeout=3)
            self.assertEqual(err.exception.code,405)
            self.assertFalse(state.ready())

if __name__=="__main__":
    unittest.main()
