# TaskFlow Free Domain & HTTPS Plan (Google Cloud + `sslip.io` + Nginx + Certbot)

Instant, zero-cost plan to give your TaskFlow deployment on **Google Cloud Compute Engine** a real domain (`<IP-with-dashes>.sslip.io`) and **free Let's Encrypt HTTPS** using **Nginx + Certbot**.

---

## Target Architecture

```text
Browser (https://<IP-with-dashes>.sslip.io)
  └──► [Host Nginx] (ports 80 & 443 — Let's Encrypt SSL via Certbot + HTTP→HTTPS redirect)
         └──► http://127.0.0.1:4200  [Docker: taskflow-web (nginx:1.27-alpine)]
                ├── /*      → Angular 22.3 SPA
                ├── /api/   → [Docker: taskflow-api (.NET 10 :8080)]
                └── /hubs/  → [Docker: taskflow-api (SignalR WebSockets)]
                                ├── [Docker: taskflow-postgres]
                                └── [Docker: taskflow-mailpit]
```

**Why `sslip.io` + Nginx + Certbot:**
- **Zero signup / zero cost:** Any `<IP-with-dashes>.sslip.io` (or `taskflow.<IP-with-dashes>.sslip.io`) automatically resolves to your VM's IP via DNS.
- **Real trusted HTTPS:** Let's Encrypt issues a valid SSL certificate for your `sslip.io` hostname and Certbot auto-renews it.
- **Zero changes to `docker-compose.yml`:** Host Nginx terminates TLS and proxies HTTP + SignalR WebSockets straight to `127.0.0.1:4200`.

---

## Step 1: Reserve a Static External IP on Google Cloud

Because your `sslip.io` domain is tied to your IP, promote your VM's IP to static so it never changes on restart:
1. Open **Google Cloud Console** → **VPC network** → **IP addresses**.
2. Find your VM's External IP → click **Promote to static IP address** (e.g., `taskflow-static-ip`).

---

## Step 2: Open Ports `80` and `443` in GCP VPC Firewall

1. Go to **VPC network** → **Firewall** → **Create Firewall Rule**:
   - **Name:** `allow-http-https`
   - **Direction:** `Ingress`
   - **Action on match:** `Allow`
   - **Targets:** `All instances in the network` (or your VM's target tag)
   - **Source IPv4 ranges:** `0.0.0.0/0`
   - **Protocols and ports:** `TCP` → `80, 443`
2. Click **Create**.

---

## Step 3: Compute Your `sslip.io` Domain on the Server (SSH)

Run this on your GCP VM to auto-generate and verify your `sslip.io` domain:

```bash
export DOMAIN="taskflow.$(curl -s ifconfig.me | tr '.' '-').sslip.io"
echo "Your domain: $DOMAIN"
getent hosts "$DOMAIN"
```

You should see your VM's External IP next to `taskflow.<ip-with-dashes>.sslip.io`.

---

## Step 4: Install Nginx & Certbot on the Server

```bash
sudo apt update
sudo apt install -y nginx certbot python3-certbot-nginx
```

---

## Step 5: Configure Nginx Reverse Proxy (with SignalR WebSockets)

Run this block (uses `$DOMAIN` from Step 3):

```bash
sudo tee /etc/nginx/sites-available/taskflow > /dev/null << EOF
map \$http_upgrade \$connection_upgrade {
    default upgrade;
    ''      close;
}

server {
    listen 80;
    server_name ${DOMAIN};

    location / {
        proxy_pass http://127.0.0.1:4200;
        proxy_http_version 1.1;
        proxy_set_header Upgrade \$http_upgrade;
        proxy_set_header Connection \$connection_upgrade;
        proxy_set_header Host \$host;
        proxy_set_header X-Real-IP \$remote_addr;
        proxy_set_header X-Forwarded-For \$proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto \$scheme;
        proxy_read_timeout 3600s;
    }
}
EOF

sudo ln -sf /etc/nginx/sites-available/taskflow /etc/nginx/sites-enabled/taskflow
sudo rm -f /etc/nginx/sites-enabled/default
sudo nginx -t && sudo systemctl reload nginx
```

---

## Step 6: Issue Free Let's Encrypt SSL Certificate

```bash
sudo certbot --nginx -d "$DOMAIN" --redirect
```

- Enter your email when prompted (for renewal notices), agree to the ToS, and Certbot will automatically configure HTTPS on port `443` and redirect `http://` → `https://`.
- Verify auto-renewal:
  ```bash
  sudo certbot renew --dry-run
  ```

> **Note on Let's Encrypt rate limits:** If `sslip.io` ever hits a shared-domain rate limit, just switch `DOMAIN` to a free **[DuckDNS](https://www.duckdns.org/)** subdomain (`yourname.duckdns.org`) and re-run Steps 5–6.

---

## Step 7: Verify & Harden

1. Open `https://taskflow.<IP-with-dashes>.sslip.io` in your browser:
   - Confirm the valid HTTPS padlock and automatic `http://` → `https://` redirect.
   - Log in, verify `/api/` calls, and verify SignalR live connection (`wss://.../hubs/notifications`).
2. **Optional Production Hardening:**
   - Remove the temporary `allow-port-4200` rule in GCP Firewall (so all public traffic enters only through `80`/`443`).
   - Keep `8080` and `8025` closed publicly.
   - Set `ASPNETCORE_ENVIRONMENT=Production` in `~/TaskFlow/.env` when ready.
