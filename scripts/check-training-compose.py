"""Validate normalized Compose topology before launching the local training container."""
import json
import sys

document = json.load(sys.stdin)
services = document["services"]
training = services["training"]
# Its own published network, plus a closed one where only the API receives finished matches.
assert set(training["networks"]) == {"training-local", "training-results"}, "training must be on its own networks"
for name, service in services.items():
    if name != "training":
        assert "training-local" not in service.get("networks", {}), f"unexpected training network member: {name}"
    if name not in ("training", "api"):
        assert "training-results" not in service.get("networks", {}), f"unexpected results network member: {name}"
assert document["networks"]["training-results"].get("internal") is True, "results network must be closed"
assert len(training["ports"]) == 1
port = training["ports"][0]
assert port["host_ip"] == "127.0.0.1" and int(port["target"]) == 8099 and int(port["published"]) == 8099
assert port.get("protocol", "tcp") == "tcp"
assert training.get("network_mode") is None
print("TRAINING_COMPOSE_ISOLATION_OK")
