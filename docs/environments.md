# Environments, CI/CD and Branching

How code moves from a topic branch to production. The decisions behind this are in [architecture-decisions.md](architecture-decisions.md).

## Environments

| | dev | test | prod (later) |
| --- | --- | --- | --- |
| Resource group | `rg-ttb-nonprod-eastus` | `rg-ttb-nonprod-eastus` | `rg-ttb-prod-eastus` |
| App Service plan | `asp-ttb-nonprod-eastus` (**F1 Free Linux**, shared) | `asp-ttb-nonprod-eastus` | `asp-ttb-prod-eastus` (**B1 Linux, Always On**) |
| Web app (Express) | `as-ttb-ui-dev-eastus` | `as-ttb-ui-test-eastus` | `as-ttb-ui-prod-eastus` |
| API app (.NET) | `as-ttb-api-dev-eastus` | `as-ttb-api-test-eastus` | `as-ttb-api-prod-eastus` |
| Deploys when | a PR merges into `dev/*` | a PR merges into `release/*` or `hotfix/*` | a person approves the tested `release/*` artifact |
| Square | Sandbox | Sandbox (seeded test data) | Production |
| Frontend config | `environment.dev-cloud.ts` (`-c devCloud`) | `environment.test.ts` (`-c test`) | `environment.ts` (`-c production`) |
| URL | `*.azurewebsites.net` | `*.azurewebsites.net` | Site on the custom domain, API on `api.<domain>`, managed certificates |
| Cost | $0 | $0 | ~$13/mo |

- **Infrastructure as code:** Bicep in `infra/` (`main.bicep`, `nonprod.bicepparam`, and `prod.bicepparam` at M5). See [Infrastructure](#infrastructure) below.
- **Secrets:** every secret lives in **Key Vault** in every environment, and app settings hold only Key Vault references. See [architecture-decisions.md §M](architecture-decisions.md#m-security). GitHub signs in to Azure with **OIDC federated credentials**, so no Azure secrets are stored in GitHub. See [GitHub → Azure sign-in](#github--azure-sign-in-oidc).
- **Monitoring:** Application Insights, fed by the **Azure Monitor OpenTelemetry Distro** in the .NET API and the Express server (requests, 404s and errors; query strings dropped before export), plus the App Insights JavaScript SDK in the browser. W3C `traceparent` headers link browser → API → Square into one transaction (CORS allows `traceparent`/`tracestate`). PII is redacted before export, with sampling and a daily cap to stay within the 5 GB/month free allowance. There's also a $5 budget alert on the subscription.
- **F1 limits:** no Always On (cold starts), 60 CPU-minutes per day, 165 MB outbound data per day, 1 GB RAM, and no deployment slots. All four nonprod apps share one plan's quota. The smoke tests warm the app up before they run. Because of the outbound cap, large media (backdrop frames, gallery) is served from Blob Storage, not the apps (M3-09, #47).

## Infrastructure

`infra/main.bicep` deploys at subscription scope. Names follow **`<type>-ttb-<env>-<region>`** (`rg`, `asp`, `as`, `kv`, `ai`, `log`; storage can't have hyphens, so it's `storttb<env><region>`). `<env>` is `nonprod`/`prod` for shared resources and `dev`/`test`/`prod` for per-environment ones. `nonprod.bicepparam` creates:

| Resource | Name | Notes |
| --- | --- | --- |
| Resource group | `rg-ttb-nonprod-eastus` | East US, like prod |
| App Service plan | `asp-ttb-nonprod-eastus` | F1 Free Linux, shared by all four apps |
| Web apps (Express) | `as-ttb-ui-dev-eastus`, `as-ttb-ui-test-eastus` | Node 24 LTS |
| API apps (.NET) | `as-ttb-api-dev-eastus`, `as-ttb-api-test-eastus` | .NET 10 LTS |
| Key Vaults | `kv-ttb-dev-eastus`, `kv-ttb-test-eastus` | One per environment, because the secret names are the same in each. Standard, RBAC, soft delete + purge protection |
| Application Insights | `ai-ttb-dev-eastus`, `ai-ttb-test-eastus` | Workspace-based, on `log-ttb-nonprod-eastus` (30-day retention, 0.15 GB/day cap ≈ 4.5 GB/month, under the 5 GB free allowance) |
| Storage | `storttbnonprodeastus` | Standard LRS, hot. Containers `media-dev`/`media-test` (image files, public read: `Container` until `restrictMediaListing` is on, then `Blob`, so a file loads by its exact URL but nobody can list it) and private `content-dev`/`content-test` (`announcements.json` and `reviews.json`, read only by the API). HTTPS only, TLS 1.2, **shared-key access off** (uploads use Entra ID). Blob CORS allows GET from the web origins |
| Event Grid | `evgt-ttb-nonprod-eastus` (system topic on the storage account), `evgs-ttb-media-dev`, `evgs-ttb-media-test` | One topic per stage, one subscription per environment, created or updated when that environment's webhook key is provided (a deploy without it leaves an existing subscription as it is; remove one with `az eventgrid system-topic event-subscription delete`; the PR what-if never shows it). `BlobCreated`/`BlobDeleted` for `media-<env>/gallery/` and `content-<env>/announcements.json` go to `POST /api/webhooks/media` with the secret header `x-media-webhook-key`, so the API refetches within seconds (#204). Free under 100,000 operations a month |
| Budget | `budget-ttb-monthly` | $25/month on the subscription (raised from $5 on 2026-12-01: prod's always-on plan alone is about $13 a month); alerts at 80% and 100% actual and 100% forecast through the action group |
| Action group | `ag-ttb-<stage>` | Every alert (budget, Square): email to `TTB_ALERT_EMAIL`, plus SMS to `TTB_ALERT_PHONE` when set. US SMS: first 100/month free |
| Key Vault audit logs | `audit-to-log-analytics` on each vault | Every vault operation to Log Analytics, so reads of the Square secrets can be checked (#23) |
| Square alerts | `alert-ttb-square-secret-read-<env>-<region>`, `alert-ttb-square-not-connected-<env>-<region>` | **Prod only** (`squareAlerts: true`; nonprod uses the sandbox). **Secret read** (severity 1): a Square secret read by anyone but the API; if it wasn't you, follow the breach checklist. **Not connected** (severity 2): Square refused the refresh token or it's missing; rerun `tools/square-connect`. Every 15 minutes, about $0.50/month each |

Every app: system-assigned identity, HTTPS only, minimum TLS 1.2, FTP and basic-auth publishing disabled, platform CORS **unset** (the API does CORS itself). App, Key Vault and storage names are globally unique in Azure, so a deploy fails if someone else already has one. Because of purge protection, a deleted vault keeps its name for 90 days; recover it instead of redeploying.

**App settings** (none sensitive):

| App | Settings |
| --- | --- |
| web | `APPLICATIONINSIGHTS_CONNECTION_STRING`, `API_ORIGIN`, `MEDIA_BASE_URL`, `NOINDEX` (`true` outside prod) |
| api | `APPLICATIONINSIGHTS_CONNECTION_STRING`, `ASPNETCORE_ENVIRONMENT` (`Development`/`Test`), `ASPNETCORE_FORWARDEDHEADERS_ENABLED` |

The API reads all its secrets through the Key Vault configuration provider, so the vault name is its only Key Vault setting (M1-03, #11). The name lives only in `appsettings.Development.json` and `appsettings.Test.json`, picked by `ASPNETCORE_ENVIRONMENT`. Dev runs as `Development` (debug behavior included, same as local runs, which also use the dev vault). If an app ever needs a secret as a setting, use a `@Microsoft.KeyVault(SecretUri=…)` reference; `keyVaultReferenceIdentity` is already the app's own identity.

**Key Vault contents:**

| Name | Kind | Set by |
| --- | --- | --- |
| `Cors--AllowedOrigins--0…N` | secret | Bicep: the environment's web origin, then `extraCorsOrigins` (dev adds `http://localhost:4200` for local runs). If you remove an origin, delete its leftover secret by hand |
| `Admin--GoogleClientId` | secret | By hand (the Google Cloud OAuth client from #36). The admin sign-in page's button uses it and the API checks ID tokens against it. Until it is set, `POST /api/admin/session` answers 503 and nothing else changes |
| `Admin--AllowedEmails--0…N` | secret | By hand: the Google accounts that may sign in to `/admin` (the owner's). A change needs an API restart |
| `session-jwt-signing` | EC P-256 key (ES256) | Bicep. Generated in the vault and never exported; re-runs don't rotate it |
| `Square--RefreshToken` | secret | `tools/square-connect` (one-time connect, #23), under your `az login`. The API only reads it: Square's code flow never rotates it |
| `ManageLink--HmacKey` | secret | You, with `infra/scripts/Set-TtbSecrets.ps1 -Generate` (64 random bytes; it never replaces an existing key). Signs manage links (#29), and the API won't start without it. Replacing it breaks every manage link already sent |
| `MediaWebhook--Key` | secret | You, with `Set-TtbSecrets.ps1 -Generate` (never replaces an existing key). The API checks it on `POST /api/webhooks/media`; Event Grid sends the same value in the `x-media-webhook-key` delivery header (secret attribute), so the subscription deploy needs it as `TTB_MEDIA_WEBHOOK_KEY_<ENV>` (below). Rotate: set the new value in the vault, redeploy the API, then redeploy with the new `TTB_MEDIA_WEBHOOK_KEY_<ENV>` set (a deploy without it leaves the subscription on the old key, and the API rejects its events) |
| `Square--ApplicationSecret`, `Square--WebhookSignatureKey`, `Recaptcha--ApiKey`, `Google--ClientSecret`, `Google--RefreshToken` | secrets | You, with `infra/scripts/Set-TtbSecrets.ps1`. Bicep never writes them, so a re-run can't overwrite a real value |

**Role assignments:**

| Who | Role | Scope |
| --- | --- | --- |
| web + api identities | Key Vault Secrets User | their environment's vault |
| api identity | Key Vault Crypto User | the `session-jwt-signing` key only |
| you (`TTB_ADMIN_OBJECT_ID`) | Key Vault Crypto User | dev's `session-jwt-signing` key only (`canAdminSignSessions`), so local runs can issue session tokens |
| you (`TTB_ADMIN_OBJECT_ID`) | Key Vault Secrets Officer | each vault |
| `id-ttb-deploy-<env>-<region>` (GitHub, #10) | Website Contributor | its environment's web and API apps only |
| `id-ttb-deploy-<env>-<region>` (GitHub, #10) | Storage Blob Data Contributor | its environment's media container only |
| api identity | Storage Blob Data Contributor | its environment's `media-<env>` container: lists the gallery (#204) and, from the admin area, adds and deletes gallery photos and announcement images. The older Reader assignment is redundant and can be removed |
| api identity | Storage Blob Data Contributor | its environment's `content-<env>` container: reads `announcements.json` and `reviews.json`, writes contact messages (#286) and saves announcements from the admin area |
| you (`TTB_ADMIN_OBJECT_ID`) | Storage Blob Data Contributor (`canAdminWriteMedia`, else Reader) | the media and content containers |
| `id-ttb-preview-nonprod-<region>` (GitHub PRs, #10) | Reader + `TTB What-If Previewer` (custom: what-if and validate only) | the subscription |

No app can write to Key Vault (#23). Bicep doesn't delete role assignments it no longer declares, so after redeploying, remove the old API write grant by hand: `az role assignment list --scope <vault id> --assignee <api principal id>` shows it as Key Vault Secrets Officer; delete it with `az role assignment delete --ids <id>`.

**Lockdown:**

| Control | Nonprod | Prod (M5) |
| --- | --- | --- |
| `CanNotDelete` lock on the resource group (`lock-ttb-<stage>-<region>`) | On | On |
| App access restrictions: deny by default, allow `TTB_ALLOWED_IPS` + the `AzureCloud` service tag (GitHub runners, for smoke tests); the API also allows Square's sandbox webhook IPs (#31) and the `AzureEventGrid` service tag (#204; the UI app doesn't get it) | On (`restrictAppAccess = true`), and an environment can override it with `restrictAppAccess: false` in `nonprod.bicepparam` (test did until 2026-12-22, so the client could test from anywhere; it is locked again) | Off: the site is public. Geo-filtering to DC/MD/VA is a separate M5 decision |
| Key Vault firewall: deny by default, allow the apps' outbound IPs + `TTB_ALLOWED_IPS` | On | On |

- The **lock** blocks deletes, not changes. To tear nonprod down, delete the lock first (`az lock delete --name lock-ttb-nonprod-eastus --resource-group rg-ttb-nonprod-eastus`).
- The **Kudu deploy endpoint** (`*.scm.azurewebsites.net`) keeps its own open rules so CI can deploy; basic auth is off there, so it needs an Entra sign-in.
- `AzureCloud` covers every Azure IP, so anyone running a VM in Azure can reach dev/test too. That's the price of letting GitHub-hosted runners in; the apps still need a session token for anything useful.
- **Your IP changes** (home internet, phone hotspot): when dev/test or the vault start returning 403, set `TTB_ALLOWED_IPS` to the new IP and re-run `create`.
- **Square sandbox webhooks** (M2) come from Square's servers and will be blocked by the dev/test restrictions. When webhooks land, add Square's published IP ranges to `allowedIpRanges`, or send sandbox webhooks to a test tool instead.
- On F1 the apps' **outbound IPs** are shared and can change if Azure moves the app. If the API suddenly can't read Key Vault, re-run `create` to refresh the firewall.

### Deploying

You need the Azure CLI and **Owner** (or Contributor + User Access Administrator) on the subscription.

```powershell
az login
$env:TTB_ALERT_EMAIL     = '<the app-activity email>'
$env:TTB_ALERT_PHONE     = '<10-digit US mobile>'   # optional: the same alerts by SMS
$env:TTB_ADMIN_OBJECT_ID = az ad signed-in-user show --query id -o tsv
$env:TTB_ALLOWED_IPS     = (Invoke-RestMethod https://api.ipify.org)   # comma-separate more than one
az deployment sub what-if --location eastus --parameters infra/nonprod.bicepparam
az deployment sub create  --location eastus --parameters infra/nonprod.bicepparam
./infra/scripts/Set-TtbSecrets.ps1 -Environment dev -Generate    # random keys first; the API won't start without them
./infra/scripts/Set-TtbSecrets.ps1 -Environment dev    # then both again with -Environment test
az deployment sub create --name reports --location eastus --parameters infra/reports.bicepparam   # CI reports, see below
```

Personal values come from environment variables, so they never land in this public repo. A second `create` should report no changes in `what-if`. `budgetStartDate` is fixed in the param file; Azure rejects a monthly budget whose start date is before the current month, so if the first deploy happens after October 2026, move it to the first of that month.

CI (`.github/workflows/infra.yml`) builds and lints the Bicep on every PR that touches `infra/`, then runs what-if as the read-only preview identity (below). It never deploys: `create` is still run by hand.

### Media rollout (#204)

The gallery and announcements move behind the API, so the order matters: the deployed UI still lists `media-<env>` anonymously and reads `content/announcements.json` from it, and Event Grid validates the webhook against the running API. Do dev first, then test. Prod follows the same steps once it exists.

1. **Key and API.** `./infra/scripts/Set-TtbSecrets.ps1 -Environment dev -Generate` creates `MediaWebhook--Key`. Merge the API half (#262) and let CD deploy it to dev.
2. **Containers, roles and secret access** (subscription still off): run `create` as in [Deploying](#deploying). This adds `content-<env>`, the API's Reader roles and the admin's Contributor role on it, the Event Grid system topic and the `AzureEventGrid` access rule. Nothing user-visible changes.
3. **Move `announcements.json`** (the old copy keeps the current UI working until the new UI ships, so delete it only then):

   ```powershell
   az storage blob copy start --auth-mode login --account-name storttbnonprodeastus `
     --source-container media-dev --source-blob content/announcements.json `
     --destination-container content-dev --destination-blob announcements.json
   az storage blob show --auth-mode login --account-name storttbnonprodeastus --container-name content-dev --name announcements.json --query properties.copy.status
   curl https://as-ttb-api-dev-eastus.azurewebsites.net/api/announcements   # from an allowed IP
   ```

4. **Subscription.** Put the environment's vault key in the environment and deploy again; an environment without its key gets no subscription, so dev can go first. The API must be running, or Event Grid's handshake fails and the deploy errors:

   ```powershell
   $env:TTB_MEDIA_WEBHOOK_KEY_DEV  = az keyvault secret show --vault-name kv-ttb-dev-eastus  --name MediaWebhook--Key --query value -o tsv
   az deployment sub create --location eastus --parameters infra/nonprod.bicepparam
   ```

   Upload a photo to `media-dev/gallery/`; it should show on the home page within seconds. For test, repeat with `TTB_MEDIA_WEBHOOK_KEY_TEST` and `kv-ttb-test-eastus` once its API runs.
5. **Stop anonymous listing**, after the UI that reads `/api/gallery` is live: delete the old `media-<env>/content/announcements.json`, then set that environment's `restrictMediaListing` to `true` in `infra/nonprod.bicepparam` and deploy again. Check that `https://storttbnonprodeastus.blob.core.windows.net/media-dev?restype=container&comp=list` now answers 404/403 anonymously while a direct image URL still loads.

**Moving `reviews.json`.** The API reads `reviews.json` from `content-<env>` instead of `media-<env>/content/`. Per environment: deploy the API first (until the file is in `content-<env>` the site hides the reviews section), copy the file the same way as step 3 (`--source-blob content/reviews.json --destination-blob reviews.json`), check `/api/reviews`, then delete `media-<env>/content/reviews.json`. Deploying Bicep afterwards is optional: it adds `reviews.json` to the Event Grid filter, so an edit shows within seconds; without it an edit shows when the 60-minute cache refreshes.

The storage CORS rule is unchanged: the UI no longer needs it for the gallery, but the backdrop frames may still be fetched cross-origin, so trim it as a separate change.

### Google reCAPTCHA (#34)

`POST /api/session` asks Google's reCAPTCHA `createAssessment` API about each visitor. The API won't start without `Recaptcha:ProjectId` and `Recaptcha:SiteKey` (not secret: `appsettings.{Environment}.json`) and the `Recaptcha--ApiKey` secret, so set these up before a build with #34 deploys. It's free up to 10,000 assessments a month. One Google Cloud project serves every environment (the same one the reviews API will use, #36):

```powershell
gcloud services enable recaptchaenterprise.googleapis.com apikeys.googleapis.com
# One score key per environment. Nonprod keys return a fixed score, so dev and test never depend on real traffic;
# rerun with --testing-score=0.1 to try the call/text fallback.
gcloud recaptcha keys create --display-name=ttb-dev  --web --integration-type=score --domains=as-ttb-ui-dev-eastus.azurewebsites.net,localhost --testing-score=0.9
gcloud recaptcha keys create --display-name=ttb-test --web --integration-type=score --domains=as-ttb-ui-test-eastus.azurewebsites.net --testing-score=0.9
# Prod (M5): no --testing-score, domains = the custom domain.
```

In PowerShell, quote the `--domains` list: an unquoted comma splits it into separate arguments.

- The project, `thad-the-barber`, is `Recaptcha:ProjectId` in `appsettings.json`. Put each key's ID (the site key) in that environment's `appsettings.{Environment}.json` as `Recaptcha:SiteKey`, and in the UI's `environment.*.ts` as `recaptchaSiteKey`.
- Each environment has its own API key (`Development`, `Test`, `Production`), restricted to the reCAPTCHA API. Copy one to the clipboard without printing it, then save it as `Recaptcha--ApiKey` with `./infra/scripts/Set-TtbSecrets.ps1 -Environment <env>`: `gcloud services api-keys get-key-string <uid> --format="value(keyString)" | Set-Clipboard` (`gcloud services api-keys list` shows the uids). The API sends the key in a header, never the URL.
- `Recaptcha:MinScore` (default 0.5) is the threshold; override it in `appsettings.{Environment}.json`.

### GitHub → Azure sign-in (OIDC)

GitHub Actions signs in with **user-assigned managed identities** that trust GitHub's OIDC tokens (federated credentials), so there's no client secret or publish profile anywhere. Bicep creates them with the rest of the stage; they're free.

| Identity | Trusts (OIDC subject) | Can do |
| --- | --- | --- |
| `id-ttb-deploy-dev-eastus` | jobs in GitHub environment `dev` | deploy `as-ttb-ui-dev-eastus` + `as-ttb-api-dev-eastus`, upload to `media-dev` |
| `id-ttb-deploy-test-eastus` | jobs in GitHub environment `test` | the same for the test apps and `media-test` |
| `id-ttb-preview-nonprod-eastus` | `pull_request` jobs | read the subscription and run what-if (no writes) |
| `id-ttb-reports-ci-eastus` | `pull_request` jobs, and jobs on `main` without an environment (the nightly smoke) | write to the `reports` container only ([CI reports](#ci-reports)) |
| prod (M5) | jobs in GitHub environment `production` | created by `prod.bicepparam` |

- One identity per environment, rather than one app registration for all of them, so the `dev` sign-in can't touch test (they share a resource group).
- The subjects use the repo's **immutable** form, `repo:The-Last-Barbershop-of-Ladysmith@118852654/thad-the-barber@1391006695:environment:dev` (owner and repo IDs, GitHub's default for this repo). A renamed or re-created repo won't match. If GitHub's subject format ever changes, update `githubSubjectPrefix` in `main.bicep`.
- Fork pull requests get no OIDC token, so they can't use any identity.

**GitHub environments** (created by `infra/scripts/Set-TtbGitHub.ps1`):

| Environment | Deploys from | Approval | `AZURE_CLIENT_ID` variable |
| --- | --- | --- | --- |
| `dev` | `dev/*` | none | `id-ttb-deploy-dev-eastus` |
| `test` | `release/*`, `hotfix/*` | none | `id-ttb-deploy-test-eastus` |
| `production` | `release/*`, `hotfix/*` | required reviewer (you) | added at M5 |

Repo variables `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID` and `AZURE_PREVIEW_CLIENT_ID` (IDs, not secrets). The what-if job also needs the `TTB_ALERT_EMAIL`, `TTB_ALERT_PHONE`, `TTB_ADMIN_OBJECT_ID` and `TTB_ALLOWED_IPS` values; they're repo **secrets** so the public workflow logs mask them. After deploying, set up GitHub with the same `TTB_*` variables still set in your shell:

```powershell
./infra/scripts/Set-TtbGitHub.ps1    # safe to re-run, e.g. after your IP changes
```

Once `infra/reports.bicep` is deployed, the script also sets `REPORTS_URL`, `REPORTS_STORAGE_ACCOUNT` and `AZURE_REPORTS_CLIENT_ID` from the `reports` deployment's outputs. CI publishes reports only while `REPORTS_URL` is set.

`.github/workflows/azure-login.yml` checks the sign-in: on a push to `dev/*` it signs in as dev (on `release/*` or `hotfix/*`, as test), confirms it can see its own two apps, and fails if it can see the other environment's.

### CI reports

Every Playwright, Lighthouse and API coverage report opens in the browser from a link in the PR comment or the run summary, behind a Microsoft Entra sign-in that only you pass (#137). `infra/reports.bicep` is its own deployment, after `main.bicep`, because it creates Entra objects (Microsoft Graph Bicep), which what-if can't preview. CI builds and lints it but doesn't run what-if on it. Deploying it needs the Entra right to create app registrations, which you have as the tenant's admin.

| Resource | Name | Notes |
| --- | --- | --- |
| Resource group | `rg-ttb-ci-eastus` | Holds every environment's reports. `CanNotDelete` lock `lock-ttb-ci-eastus` |
| Storage | `storttbcieastus`, container `reports` | Standard LRS. No anonymous access, no shared keys (Entra only), TLS 1.2, no static website. Lifecycle: Hot for 30 days, then Cool (links keep working), deleted after 365 days |
| Viewer app | `as-ttb-reports-nonprod-eastus` | .NET 10 ([`tools/report-viewer/`](../tools/report-viewer/)) on the nonprod F1 plan, so it's in `rg-ttb-nonprod-eastus`. Same access restrictions as the other nonprod apps |
| Entra app | `Thad the Barber reports viewer (nonprod)` (`uniqueName` `ttb-reports-viewer-nonprod`) | App Service authentication signs in with it. **Assignment required**, and only you (`TTB_ADMIN_OBJECT_ID`) are assigned. The auth settings also allow only your object ID (`allowedPrincipals`) |
| Identity | `id-ttb-reports-auth-nonprod-eastus` | Assigned to the viewer only. The Entra app trusts it through a federated credential, which replaces the client secret (`OVERRIDE_USE_MI_FIC_ASSERTION_CLIENTID`), so there's no secret to rotate |
| Identity | `id-ttb-reports-ci-eastus` | Pull requests and the nightly smoke run upload with it (table above) |

| Who | Role | Scope |
| --- | --- | --- |
| viewer (system-assigned identity) | Storage Blob Data Reader | `reports` |
| `id-ttb-reports-ci-eastus` | Storage Blob Data Contributor | `reports` |
| `id-ttb-deploy-dev-eastus`, `id-ttb-deploy-test-eastus` | Storage Blob Data Contributor | `reports` (smoke reports) |
| `id-ttb-deploy-dev-eastus` | Website Contributor | the viewer app (`cd-dev` deploys it) |

**Layout** in `reports`. A folder without an `index.html` lists its subfolders, newest run first:

| Path | Report | Written by |
| --- | --- | --- |
| `pr/<pr#>/<run-id>/e2e/` | Playwright HTML report (mocked suite) | `ci.yml` `report` job |
| `pr/<pr#>/<run-id>/lighthouse/` | `<page>.report.html` for home, book, privacy, accessibility and contact | `ci.yml` `report` job |
| `pr/<pr#>/<run-id>/coverage/` | ReportGenerator HTML coverage report for the API | `ci.yml` `report` job |
| `deploy/<env>/<run-id>/smoke/` | smoke report after each deploy | `deploy.yml` `publish-smoke` |
| `nightly/test/<run-id>/smoke/` | nightly smoke report | `deploy.yml` `publish-smoke` |

- Fork and Dependabot PRs get no OIDC token, so they skip publishing. Their checks still pass, and the zip artifacts stay as the fallback for every run.
- The test environment only admits `release/*` and `hotfix/*`, but scheduled runs come from `main`. So the nightly upload runs without an environment and signs in as `id-ttb-reports-ci-eastus`, which trusts `main` and can only write reports.
- `cd-dev` redeploys the viewer when `tools/report-viewer/` changes on `dev/*`.
- **F1 limits** apply to the viewer: it cold-starts, and every report you open counts toward the plan's shared 165 MB/day outbound cap. Responses carry ETags, so reopening a report costs a 304 instead of the whole file.
- **Cost:** storage only, a few cents a month at this volume. The app runs on the free plan, and the Entra app and identities are free.
- **Checking the lockdown:** a signed-out browser is sent to the Entra sign-in; another account in the tenant is refused (not assigned); a plain `curl` to a blob URL on `storttbcieastus` is refused (public access is off).

## CI (every pull request)

| Check | What runs |
| --- | --- |
| `ui` | `npm ci` → `ng lint` → `ng test` (Vitest) → `build:express:test`, uploaded for `e2e` and `lighthouse` |
| `express` | Express `npm ci` → `npm test` (Vitest + supertest) |
| `audit` | `node tools/audit/npm-audit.mjs` (`npm audit`, failing on high or critical) on the UI and Express lockfiles, minus the dated exceptions in `tools/audit/exceptions.json`, in its own job so an advisory does not skip the builds and tests |
| `api` | `dotnet build` → `dotnet test` (xUnit) → report viewer tests → ReportGenerator coverage (line and branch per class) → line and branch coverage ≥ 80% |
| `e2e` | Playwright with a mocked API and `@axe-core/playwright`, on Chromium, desktop + mobile (WebKit runs nightly and before release deploys in `e2e-webkit.yml`), against the `ui` job's `test` build served by Express (real CSP header and 404s) |
| `lighthouse` | Lighthouse on `/`, `/book`, `/privacy`, `/accessibility` and `/contact` of the `ui` job's build, served by Express with prod's headers (`NOINDEX=false`): accessibility ≥ 95, best practices and SEO ≥ 90, performance ≥ 60 on `/` and ≥ 50 on `/book` (the other pages report performance only); noindex pages (`/book/manage`, 404) are left out because they cannot pass SEO |

All five checks must pass before a merge. The `report` job publishes the Playwright, Lighthouse and coverage reports to the [CI reports](#ci-reports) viewer and links them from the PR comment and each job summary. The same reports, plus traces, screenshots and video, are also uploaded as zip artifacts.

## CD (deploy pipeline)

```
merge → dev/X.Y      build web (-c devCloud, prerender vs dev API) + api → deploy dev apps → smoke (dev)
merge → release/X.Y  build API ARTIFACT once + web (-c test) + web (-c production), same commit
                     → deploy api + web-test to test → smoke + sandbox booking round trip (test)
approve production   deploy SAME API ARTIFACT + the prod web build → prod → smoke (read-only)
                     → merge release/X.Y → main → tag vX.Y.0 → GitHub Release → delete dev/X.Y
nightly              smoke (test)
```

- **API: build once.** The API artifact that passed test is the one that reaches prod; its environment differences come only from app settings and Key Vault (the CORS origins array, secrets).
- **Web: built per environment** from `environment.*.ts` (✅ chosen over runtime config). The test and prod web builds come from the same commit in the same run, so they only differ in environment values and prerendered data.
- **CORS** is set only in the .NET app, from the `Cors--AllowedOrigins--N` array in Key Vault. App Service's platform CORS stays empty.
- **Rollback:** re-run the deploy with the previous release artifact.

Workflows: [`cd-dev.yml`](../.github/workflows/cd-dev.yml) (push to `dev/**`) calls the reusable [`build.yml`](../.github/workflows/build.yml), then [`deploy.yml`](../.github/workflows/deploy.yml).

- `build.yml` names artifacts `ttb-ui-<env>-<version>-<sha7>` and `ttb-api-<version>-<sha7>`, where `<version>` is the branch name after its first slash.
- `deploy.yml` signs in as the environment's identity, zip-deploys each given artifact, waits until the site's `/healthz` and the API's `/api/health` report the deployed commit, then runs the smoke suite against that environment's URLs.
- On dev, only the app(s) a push changed are rebuilt and redeployed. A docs-only push deploys nothing, and a manual run deploys both. Dev has no rollback: a red run emails the owner and the fix rolls forward.
- The UI zip is the whole Express app (`thad-the-barber-express/`, production packages only) with the Angular build in `public/app/thad-the-barber-ui` and a `build-info.json` (version and commit) for `/healthz`. App Service runs its `npm start`. `build.yml`'s `ui-builds` entries name the UI script to run, `build:express:<build>`, whose post-build hook writes `brand.css`, `shop.json` and `csp-sources.json`.
- [`cd-test.yml`](../.github/workflows/cd-test.yml) runs on pushes to `release/**` and `hotfix/**`. It builds the API and two UI builds (`-c test`, `-c production`) once, keeps them for 90 days, deploys the API and the test UI to test, then runs smoke. The prod UI build and the same API artifact wait for the production job (#92). The sandbox booking round trip joins the smoke suite with #28/#29.
- **Rollback (test):** run `cd-test` by hand on the release branch with the run ID of the last good build. It redeploys that run's artifacts without rebuilding. The `test` environment only admits `release/*` and `hotfix/*`, so pick the release branch in the run dialog.
- **Nightly:** `cd-test` smoke-tests test every day at 09:17 UTC. Scheduled runs only fire from the default branch, so this starts once the workflow reaches `main` with the first release.

## Branching and release flow

```
main ──────────────●────────────────────────●──── (tag v1.2.0)
                    \                      ↑ auto-merge after prod approval
release/1.2          ●──────●─────────●────┘   (kept; hotfixes land here)
                      \      ↑ merge   ↑ merge          → deploys TEST
dev/1.2                ●──●──●────●────●  (deleted after release)   → deploys DEV
                         ↑ squash  ↑ squash
Topic/123-ticker-bar ────┘         Topic/130-…   (one per issue, deleted on merge)
```

| Step | Branch | Merge style | Result |
| --- | --- | --- | --- |
| Start a release | Cut `release/X.Y` from `main`, then `dev/X.Y` from it | n/a | n/a |
| Work an issue | `Topic/<issue#>-<slug>` off `dev/X.Y` | **Squash** into `dev/X.Y`, with `Closes #<issue>` | Dev deploy + smoke |
| Feature or epic done | PR `dev/X.Y` → `release/X.Y` | **Merge commit** | Test deploy + smoke + sandbox round trip |
| Ship | Approve the `production` environment | Automated | Prod deploy, then merge to `main`, tag `vX.Y.0`, publish release notes, delete `dev/X.Y` |
| Hotfix | `hotfix/X.Y.Z-<slug>` off `release/X.Y` | PR into `release/X.Y` | Test → approval → prod → `main` + tag, then an automatic PR into the active `dev/*` |

**Rules:**
- **Names in use:** `X.Y` stands for the release name. The active dev branch is **`dev/angry-apple-1.0.0.0`**, and its release branch will be `release/angry-apple-1.0.0.0`. Topic branches use a **capital `Topic/`**, because a lowercase `topic/` collides with the existing `Topic/` ref folder on Windows and the push fails.
- Closing keywords (`Closes #N`) only close issues when the change reaches `main`. Until then, close finished issues by hand with a link to the PR.
- Only one `dev/*` branch is active at a time, because there's one dev environment.
- Never squash between long-lived branches. It rewrites history and causes false conflicts later.
- Cut the next `dev/*` from `main` after a release. If it was cut earlier, the release workflow opens a `main` → `dev/*` PR.
- Versions follow SemVer. `release/X.Y` ships as `vX.Y.0`, and hotfixes bump the patch number.
- Branch rulesets for `main`, `release/*` and `dev/*` allow changes by PR only and require all four checks. On a private repo, rulesets are only enforced on a paid GitHub plan; otherwise the checks still run but can't block a merge.

## Themed map (#223)

The visit section shows a Google Static Maps image built in the UI from `staticMapApiKey` and `staticMapId` in `thad-the-barber-ui/src/environments/environment.*.ts`. Both are public in the page and in this public repo, so neither is a secret or in Key Vault; the key is protected in Google Cloud. With either empty the map stays hidden. One key and one Map ID serve every environment. Check by hand:

- Enable **Maps Static API** and create one key restricted to that API and to Websites (HTTP referrers): each environment's site address and `http://localhost:4200/*` and `http://localhost:3000/*`, each ending in `/*`. Add the production domain when it exists. It is a separate key from `Recaptcha--ApiKey`, which is server-side and can't have a referrer restriction.
- Set a quota of about 300 requests per day on the Maps Static API so the free monthly allowance can't be exceeded; past it the image fails and the map hides.
- Create a map style and a Map ID (Google Cloud Console, Google Maps Platform, Map Management) in the site's dark copper colours.
- Put the key and Map ID in all four `environment.*.ts` files.
