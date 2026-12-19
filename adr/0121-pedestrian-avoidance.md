# ADR 0121 — Predictive pedestrian avoidance

Social walkers evaluate a bounded set of speed and direction candidates against nearby public physical observations. A short side preference stabilizes passing decisions. Use a shared tick-start snapshot to avoid dependence on body update order.

This is local steering. The authoritative body still sweeps every step and retains its acceleration limits. No role or appearance is used in the decision, and player movement remains manual. Native visual and multiplayer review remain acceptance gates. #226.
