# ADR 0063 — Early bounded machine HTTP boundary

Authenticate distinct machine credentials and reject browser Origin before reading or binding machine request bodies. Share one application-edge guard source between API and standalone harness without introducing a domain dependency or coupling the two executables. Limit authorized bodies to 4096 bytes, including unknown-length streams, and a five-second body-read deadline; set no-store on guarded responses. Preserve Development and harness loopback gates, scoped run proofs, JWT routes and absent disabled ranked endpoints. API source IP remains unrestricted within the existing local deployment topology. This is not a production ingress policy or a replacement for rate limits/TLS.

Source tests authored first; verification deferred. See #75 #37 #38 #32 #30.
