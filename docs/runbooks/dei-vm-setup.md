# Runbook — DEI VMs, self-hosted runners and first deployment

Status: draft 2026-12-03 (Filippo, with Claude). Traces to `PLT-T04`, `CON-DEP-02`, `CON-DEP-03`, `CON-DEP-05`, `CON-CI-03`, `CON-CI-04`, ADR-004.

Use this the day the DEI resource group is ready. It follows the files already in the repo (`infra/bootstrap-vm.sh`, `docker-compose.{dev,prod}.yml`, `.github/workflows/cd-dev.yml`, `cd-prod.yml`) and lists the settings that live outside Git. Steps marked **(check)** depend on how MyDEI gives access and must be confirmed on the day.

## 0. What you need

- Two Ubuntu VMs in the resource group: `metro-dev` and `metro-prod` (suggested: dev 4 vCPU / 8 GB / 50 GB, prod 2 vCPU / 4 GB / 30 GB).
- SSH access to both **(check: user name, IP, whether the UC VPN is needed from outside the campus)**.
- Admin rights on both GitHub repositories (`metro-core`, `metro-web`) to add runners, variables, secrets and environments.
- Outbound HTTPS from the VMs to `github.com`, `*.actions.githubusercontent.com`, `ghcr.io` and `download.docker.com` **(check with `curl -I https://ghcr.io` on the VM)**. The runner connects out; no inbound port is needed for deployments.

## 1. Prepare each VM (once per VM)

```bash
git clone https://github.com/metroisjustabus-ase2627/metro-core.git && cd metro-core
sudo bash infra/bootstrap-vm.sh dev     # on metro-prod: prod
# log out and in again so your user is in the docker group
docker run --rm hello-world
```

The script installs Docker Engine + Compose v2, creates `/opt/metro-core` and `/opt/metro-web`, and enables UFW (SSH, 80, 443; on dev also 4200 and 8080).

## 2. Secrets on the VM (never in Git — `CON-DEP-05`)

Create `/opt/metro-core/.env.dev` on `metro-dev` and `/opt/metro-core/.env.prod` on `metro-prod`, starting from `.env.example`. Generate every secret on the VM:

```bash
openssl rand -base64 48   # JWT_KEY (different value on dev and prod)
openssl rand -base64 24   # POSTGRES_PASSWORD
```

| Variable | Dev | Prod | Why it matters |
| --- | --- | --- | --- |
| `POSTGRES_PASSWORD` | generated | generated (different) | Required; compose refuses to start without it. |
| `JWT_KEY` | generated | generated (different) | Required; tokens from dev must not work on prod. |
| `SEED_STAFF_EMAIL` / `SEED_STAFF_PASSWORD` | set | set | **If the password is empty, no Staff account is created**, and no staff feature can be demonstrated. Must satisfy the password policy (8+ chars, upper, lower, digit). |
| `JWT_ACCESS_MINUTES` | 60 | **60** | `docker-compose.prod.yml` defaults to 30, but `accounts-access` (D-ACC-02) specifies 60. Set it explicitly. |
| `API_HOST_PORT` | 8080 | 8080 | Must match the `DEV_API_PORT` / `PROD_API_PORT` variables below. |

`chmod 600 /opt/metro-core/.env.*` after creating them. Repeat for `metro-web` (`/opt/metro-web/.env.<env>`: `WEB_HOST_PORT`, `API_UPSTREAM`) following that repository's compose files.

## 3. Register one runner per VM

In **each** repository: *Settings → Actions → Runners → New self-hosted runner → Linux*. Run the commands GitHub shows, as your normal user (not root), inside a folder such as `~/actions-runner-metro-core`. When `config.sh` asks for labels, give **only the environment label**:

| VM | Extra label |
| --- | --- |
| `metro-dev` | `dev` |
| `metro-prod` | `prod` |

Then install it as a service so it survives reboots:

```bash
sudo ./svc.sh install && sudo ./svc.sh start && sudo ./svc.sh status
```

Do this for `metro-core` and again for `metro-web` (its `cd-dev.yml` / `cd-prod.yml` use the same `DEV_RUNNER` / `PROD_RUNNER` variables, so set them in both repositories) (one runner folder per repository on each VM), unless the runner is registered at organisation level, which serves both repositories with one runner per VM.

## 4. GitHub settings (per repository)

**Variables** (*Settings → Secrets and variables → Actions → Variables*):

| Variable | Value | Note |
| --- | --- | --- |
| `DEV_RUNNER` | `dev` | **Use the custom label, not `self-hosted`.** Both VMs carry the `self-hosted` label, so `runs-on: self-hosted` could send a Dev deployment to the Prod VM. |
| `PROD_RUNNER` | `prod` | Same reason. |
| `DEV_API_PORT`, `PROD_API_PORT` | `8080` | Only if you changed `API_HOST_PORT`. |
| `DEV_PUBLIC_URL`, `PROD_PUBLIC_URL` | `http://<vm-address>:8080` | Shown on the deployment page. |
| `CI_RUNNER` | leave **unset** | If set, `cd-dev.yml` also accepts it as the deploy runner, and CI build jobs would move to the VM. Keep CI on GitHub-hosted runners until the integration-test job (`PLT-T05`) needs the VM. |

**Environments** (*Settings → Environments*):

- `development`: no protection rules.
- `production`: add **Required reviewers** (at least one other team member). This is the manual gate of Continuous Delivery (`CON-CI-03`). Without it, `cd-prod.yml` runs without approval.

No deployment secret is needed: the workflows log in to GHCR with the job's `GITHUB_TOKEN`. The SSH fallback in the workflows (`DEV_SSH_HOST`, `DEV_SSH_KEY`) only works if the VM is reachable from the internet, which DEI VMs usually are not; leave those unset.

## 5. First deployment

1. **Dev, automatic:** push or merge anything to `main`. When CI is green, *CD - Development (VM)* runs on the `dev` runner and is no longer *skipped*. Or start it by hand: *Actions → CD - Development (VM) → Run workflow* with the 40-character SHA of a green CI run.
2. **Check:** `curl -s http://<dev-vm>:8080/health` must show `"status":"Healthy"` and `"version":"<that SHA>"`.
3. **Prod, manual:** *Actions → CDE - Production (VM) → Run workflow* with **the same SHA** that passed on Dev. A reviewer approves; the workflow deploys, checks `/health` and the SHA, and rolls back if either fails.
4. **Evidence for the report:** screenshot both runs, the approval, and both `/health` responses. Then run *Actions → Metrics export* to update the pipeline metrics (enable it once by moving `infra/workflows/metrics.yml` to `.github/workflows/`).

## 6. Rollback test (`CON-CI-04`, `PLT-T07`)

On Dev: run *CD - Development (VM)* by hand with the SHA of an image whose `/health` cannot become healthy (for example, deploy while `POSTGRES_PASSWORD` in `.env.dev` is temporarily wrong). The job must fail, print `Rolling back to previous image tag`, and `/health` must show the previous SHA again. Restore `.env.dev` afterwards. Keep the run link as evidence.

## 7. Known gaps found while writing this runbook

| # | Gap | Effect | Where to fix |
| --- | --- | --- | --- |
| G1 | `docker-compose.prod.yml` has a single `api` container; the Blue-Green slots (`blue:8081`, `green:8082`) and the Nginx switch of ADR-004 are not implemented yet. | The first production deploys are in-place (short downtime). `CON-DEP-04` is not met until `PLT-T04` adds the two slots and the switch. | `PLT-T04` |
| G2 | `rabbitmq` and `notifications` are not in the compose files yet. | Dev/Prod run only the core and PostgreSQL. | `SUB-T03`, `SUB-T04` |
| G3 | No monitoring stack yet (Prometheus/Grafana + alert). | `NFR-OBS-03` open. | `PLT-T06` |
| G4 | Prod JWT default (30 min) differs from the spec (60 min). | Shorter sessions in prod. | Set `JWT_ACCESS_MINUTES=60` in `.env.prod` (section 2) or change the compose default. |
| G5 | The UFW rules opened by `bootstrap-vm.sh` do not limit ports that Docker publishes (Docker writes its own iptables rules). | Ports published by compose are reachable even if UFW does not list them. | Acceptable inside the DEI network; note it in the report. |
| G6 | On the Prod VM, `metro-web`'s `docker-compose.prod.yml` publishes the web app on host port 8081 by default, the same port ADR-004 reserves for the API's blue slot. | The Blue-Green switch cannot start the blue API slot while the web container holds 8081. | Set `WEB_HOST_PORT` in `/opt/metro-web/.env.prod` (for example 80 behind the Nginx proxy) or move the API slots; decide in `PLT-T04`. |
