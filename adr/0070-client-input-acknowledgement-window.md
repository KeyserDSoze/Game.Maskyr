# ADR 0070 — Client input acknowledgement window

Limit the local highest issued input to 1024 beyond the last validated server acknowledgement. At saturation discard pending strike/cast and send only a neutral retry using the last issued sequence, which is either an ignored duplicate or a safe recovery if not accepted. Never invent acknowledgement, wrap sequence or replay an action. Preserve same-process reconnect, existing server expiry and wire schema. Source tests first; execution deferred. See #82 #81 #78 #79 #16 #30.
