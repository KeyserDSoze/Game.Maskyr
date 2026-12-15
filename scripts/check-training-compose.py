"""Validate normalized Compose topology before launching the local training container."""
import json
import sys

services = json.load(sys.stdin)["services"]
training = services["training"]
assert set(training["networks"]) == {"training-local"}, "training must be on its own network"
for name, service in services.items():
    if name != "training":
        assert "training-local" not in service.get("networks", {}), f"unexpected training network member: {name}"
assert len(training["ports"]) == 1
port = training["ports"][0]
assert port["host_ip"] == "127.0.0.1" and int(port["target"]) == 8099 and int(port["published"]) == 8099
assert port.get("protocol", "tcp") == "tcp"
assert training.get("network_mode") is None
print("TRAINING_COMPOSE_ISOLATION_OK")
