# Healing Hideaway — Fedora Deployment Guide

Step-by-step guide to deploy **HealingHideaway.Web** (.NET 10 Blazor Web App) on **Fedora** (Server or Workstation) with **SQL Server 2025** on the business network.

---

## 1. Prerequisites on Fedora

Install the .NET 10 runtime/SDK, `tzdata` (for `America/Chicago`), and `git` (if building on the server):

```bash
sudo dnf install -y dotnet-sdk-10.0 tzdata git
dotnet --version
```

> **Note on `SkiaSharp` (image uploads):** Before publishing for Linux, add the Linux native assets package to `HealingHideaway.Core` so WebP encoding works on Fedora:
> ```bash
> dotnet add src/HealingHideaway.Core/HealingHideaway.Core.csproj package SkiaSharp.NativeAssets.LinuxNoDependencies
> ```

---

## 2. Trust the SQL Server TLS Certificate

In production, keep `Encrypt=true` **without** `TrustServerCertificate=true`. If your SQL Server uses a self-signed or internal CA certificate, install the `.crt`/`.pem` certificate on Fedora:

```bash
sudo cp sql-server-ca.crt /etc/pki/ca-trust/source/anchors/
sudo update-ca-trust extract
```

Verify port `1433` is reachable from the Fedora host to the SQL Server over the LAN (never open `1433` to the internet).

---

## 3. Database Setup & Migrations (Production)

On the SQL Server (as admin), create the production database and logins if not already created:

```sql
CREATE DATABASE healing_hideaway;

CREATE LOGIN hh_deploy WITH PASSWORD = '<deploy password>';
CREATE LOGIN pos_web   WITH PASSWORD = '<web password>';

USE healing_hideaway;
CREATE USER hh_deploy FOR LOGIN hh_deploy;
ALTER ROLE db_owner ADD MEMBER hh_deploy;
CREATE USER pos_web FOR LOGIN pos_web;
```

Run the migrations (**without** `--dev-sample-data`), add `pos_web` to `hh_app`, and create Lindsey's real staff login:

```bash
# 1. Run V1–V5 migrations
dotnet run --project src/HealingHideaway.Migrations -- \
  --connection "Server=<sql-server>,1433;Database=healing_hideaway;User Id=hh_deploy;Password=<deploy password>;Encrypt=true"

# 2. Add pos_web to hh_app (run via sqlcmd or SSMS in healing_hideaway):
#    ALTER ROLE hh_app ADD MEMBER pos_web;

# 3. Create Lindsey's staff login (prompts for email and password)
dotnet run --project src/HealingHideaway.Migrations -- \
  --connection "Server=<sql-server>,1433;Database=healing_hideaway;User Id=hh_deploy;Password=<deploy password>;Encrypt=true" \
  --create-staff-user
```

---

## 4. Publish the Website

Create a dedicated service user and publish the Release build to `/opt/healing-hideaway/web`:

```bash
sudo useradd --system --no-create-home --shell /sbin/nologin healinghideaway
sudo mkdir -p /opt/healing-hideaway/web
sudo dotnet publish src/HealingHideaway.Web/HealingHideaway.Web.csproj -c Release -o /opt/healing-hideaway/web
sudo chown -R healinghideaway:healinghideaway /opt/healing-hideaway
```

---

## 5. Production Environment File (`/etc/healing-hideaway/web.env`)

Store secrets outside the repo in a root/service-readable file (`0600`):

```bash
sudo mkdir -p /etc/healing-hideaway
sudo tee /etc/healing-hideaway/web.env >/dev/null <<'EOF'
ASPNETCORE_ENVIRONMENT=Production
ASPNETCORE_URLS=http://127.0.0.1:5000
ConnectionStrings__Default=Server=<sql-server>,1433;Database=healing_hideaway;User Id=pos_web;Password=<web password>;Encrypt=true
PublicSiteUrl=https://<your-domain>
EOF
sudo chown healinghideaway:healinghideaway /etc/healing-hideaway/web.env
sudo chmod 600 /etc/healing-hideaway/web.env
```

> Setting `ASPNETCORE_ENVIRONMENT=Production` automatically disables `HH_ALLOW_UNPRICED` and hides the dev-only sign-in button on `/staff/sign-in`.

---

## 6. Systemd Service

Create `/etc/systemd/system/healing-hideaway-web.service`:

```ini
[Unit]
Description=Healing Hideaway Website (.NET 10 Blazor)
After=network-online.target
Wants=network-online.target

[Service]
Type=notify
User=healinghideaway
Group=healinghideaway
WorkingDirectory=/opt/healing-hideaway/web
EnvironmentFile=/etc/healing-hideaway/web.env
ExecStart=/usr/bin/dotnet /opt/healing-hideaway/web/HealingHideaway.Web.dll
Restart=always
RestartSec=5
KillSignal=SIGINT

[Install]
WantedBy=multi-user.target
```

Enable and start it:

```bash
sudo systemctl daemon-reload
sudo systemctl enable --now healing-hideaway-web
sudo systemctl status healing-hideaway-web
```

View logs anytime with:

```bash
sudo journalctl -u healing-hideaway-web -f
```

---

## 7. HTTPS Reverse Proxy, Firewall & SELinux

Blazor Interactive Server (`/book`, `/staff/*`) requires **HTTPS** and **WebSockets**.

### Option A: Caddy (recommended — automatic HTTPS)

```bash
sudo dnf install -y caddy
```

`/etc/caddy/Caddyfile`:

```caddyfile
<your-domain> {
    reverse_proxy 127.0.0.1:5000
}
```

```bash
sudo systemctl enable --now caddy
```

### Option B: Nginx

Make sure WebSocket upgrade headers (`Upgrade`, `Connection`) are forwarded for `/_blazor`.

### Firewall & SELinux (Fedora)

```bash
sudo firewall-cmd --permanent --add-service=http
sudo firewall-cmd --permanent --add-service=https
sudo firewall-cmd --reload

# Allow Caddy/Nginx to proxy to localhost:5000 under SELinux
sudo setsebool -P httpd_can_network_connect 1
```

---

## 8. Post-Deploy Verification

1. `curl -I https://<your-domain>/` → `200 OK` with `Content-Security-Policy`, `X-Content-Type-Options: nosniff`, and `Strict-Transport-Security`.
2. `curl https://<your-domain>/robots.txt` and `https://<your-domain>/sitemap.xml` → match your `PublicSiteUrl`.
3. Open `https://<your-domain>/staff/sign-in` → confirm the dev-only sign-in button is **not** shown, and sign in with the staff user created in step 3.
4. Fill in Lindsey's address, phone, email, bio, and photo in `/staff/site` so Overview reaches **6 of 6 ready**.
