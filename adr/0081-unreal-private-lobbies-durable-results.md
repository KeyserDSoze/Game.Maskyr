# ADR 0081 — Own private lobby and persisted result presentation

Extend the development-only menu companion using the existing authenticated player lobby and receipt endpoints. Owner invitation may be explicitly copied; it is not an admission ticket. Validate lobby identity, count and ownership, and give issued handoffs precedence over stale commands. Display exact own durable receipts and rating changes, bound history to five items, preserve pending/unconfirmed status on missing receipt, and never calculate XP or rating in the client. Backend authority and public v1 unchanged. #104 #105.
