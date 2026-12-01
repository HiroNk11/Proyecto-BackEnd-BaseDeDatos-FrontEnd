"""Real-container smoke test; uses only Python standard library, no identity-provider calls."""
import json
import os
import subprocess
import time
from urllib.error import HTTPError, URLError
from urllib.request import Request, urlopen

base = os.environ.get("COMPOSE_WEB_URL", "http://127.0.0.1:8088")

def get(path, headers=None):
    try:
        response = urlopen(Request(base + path, headers=headers or {}), timeout=10)
    except HTTPError as error:
        response = error
    with response:
        return response.status, response.headers, response.read()

for attempt in range(30):
    try:
        if get("/healthz")[0] == 200:
            break
    except URLError:
        pass
    time.sleep(1)
else:
    raise AssertionError("Nginx did not become ready")

for path in ["/", "/productos", "/healthz", "/health/live", "/health/ready"]:
    status, headers, body = get(path, {"X-Correlation-ID": "compose-smoke"})
    assert status == 200, (path, status)
    if path.startswith("/health/"):
        assert json.loads(body)["status"] == "Healthy"
        assert headers["X-Correlation-ID"] == "compose-smoke"
status, _, _ = get("/api/productos")
assert status == 401, status
for index in range(30):
    # Nginx must replace attacker-controlled forwarding headers, keeping one IP quota.
    status, headers, body = get("/api/productos", {"X-Forwarded-For": f"192.0.2.{index + 1}"})
assert status == 429, status
assert headers.get_content_type() == "application/problem+json"
problem = json.loads(body)
assert problem["status"] == 429 and problem["correlationId"] == headers["X-Correlation-ID"]
assert int(headers["Retry-After"]) > 0
assert get("/health/live")[0] == 200
assert get("/health/ready")[0] == 200

# Re-run the actual initializer to prove migrations/seed/login provisioning are repeatable.
subprocess.run(["docker", "compose", "run", "--rm", "initialize"], check=True)
sql = """SET NOCOUNT ON;
IF NOT EXISTS (SELECT 1 FROM __EFMigrationsHistory WHERE MigrationId='20261201013321_PagosMercadoPagoYWebhooks') THROW 50000,'Stage 6 migration missing',1;
IF (SELECT COUNT(*) FROM Productos)<>3 THROW 50000,'Seed duplicated or missing',1;
IF (SELECT COUNT(*) FROM MovimientosStock)<>2 THROW 50000,'Seed audit missing',1;
EXECUTE AS LOGIN='comercio_app';
IF IS_SRVROLEMEMBER('sysadmin')<>0 THROW 50000,'Application login is privileged',1;
IF HAS_PERMS_BY_NAME(DB_NAME(),'DATABASE','ALTER')<>0 THROW 50000,'Application login can change schema',1;
SELECT TOP 1 Id FROM Productos;
REVERT;"""
command = 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -d ComercioPedidos -C -b -Q "' + sql + '"'
subprocess.run(["docker", "compose", "exec", "-T", "sqlserver", "bash", "-lc", command], check=True)
print("Compose smoke passed: SQL migrations, repeatable seed, restricted runtime login, Web SPA, health, correlation and 429 ProblemDetails.")
