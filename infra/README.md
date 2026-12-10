# Northwind 365 on Azure

Northwind 365 runs as one container on Azure App Service. The marketing site is at `/`, the application is under `/app`, and the health probe is `/health`. GitHub Actions builds, deploys and tests every push to `main`. Bicep in this folder describes the Azure resources.

This file is the runbook. The decision behind it is in [docs/adr](../docs/adr/20261210-deploy-to-azure-app-service-as-one-container-with-github-actions-and-bicep.md).

## What is deployed

All in one resource group (default `Northwind365`, region `australiaeast`). Names end in a 4-character suffix that is fixed for the subscription and resource group.

| Resource | Name | Notes |
|---|---|---|
| Container registry (Basic) | `acrnorthwind365<suffix>` | No admin user. Tags `sha-<commit>` (releases) and `pr-<n>-<sha7>` (previews). |
| App Service plan (Linux, P0v3) | `plan-northwind365-<suffix>` | One instance. |
| Web app | `app-northwind365-<suffix>` | Production, plus the permanent `staging` slot and up to 3 `pr-<n>` slots. |
| Managed identity | `id-northwind365-app-<suffix>` | Production and staging. AcrPull; Entra admin of the production SQL server. |
| Managed identity | `id-northwind365-pr-<suffix>` | Every PR slot. AcrPull; Entra admin of the preview SQL server. |
| SQL server | `sql-northwind365-<suffix>` | Database `northwind` (Basic, 5 DTU). Entra-only login. |
| SQL server | `sql-northwind365-preview-<suffix>` | One database `northwind-pr-<n>` per PR preview. |
| Log Analytics, Application Insights | `log-…`, `appi-…` | 30 days, 1 GB a day cap. |

There are no secrets. The app reaches SQL and ACR with its managed identity. GitHub Actions logs in to Azure with OIDC.

### Files

| Path | What |
|---|---|
| `main.bicep`, `modules/` | Everything above except the PR previews. Deployment name `northwind365-main`. |
| `modules/appSettings.bicep` | The app settings of every slot, in one function. |
| `create-pr-environment.bicep` | One PR preview: its database and its slot. |
| `bootstrap/bootstrap.sh` | One-time setup of Azure and GitHub. |
| `scripts/` | The deploy steps. The workflows call them, and you can run them from a terminal. |
| `../.github/.env` | Static names: project, image, deployment name, PR slot limit. |

## Prerequisites

You need all of these. A normal developer does not have them.

- **Owner** on the Azure subscription, or Contributor plus User Access Administrator.
- The right to **create app registrations** in Entra ID.
- **Admin** on the `SSWConsulting/Northwind365` GitHub repository.
- `az` 2.60 or later, `gh` 2.40 or later and `jq`. Log in with `az login` and `gh auth login`.
- Select the subscription: `az account set --subscription <id>`.

## 1. Bootstrap (once)

```bash
infra/bootstrap/bootstrap.sh            # shows the subscription and asks before changing anything
infra/bootstrap/bootstrap.sh --help     # options: --location, --resource-group, --repo, --app-name, --yes
```

It is safe to run again. It:

1. Registers the resource providers, checks P0v3 Linux is offered in the region and creates the resource group.
2. Creates the app registration `github-actions-northwind365` and its service principal. It adds federated credentials for exactly `repo:SSWConsulting/Northwind365:environment:staging`, `…:production` and `…:pr-preview`. There is no client secret.
3. Gives the service principal these roles, on the resource group only:
   - Contributor
   - AcrPush, and AcrDelete (for removing PR image tags)
   - Role Based Access Control Administrator, with a condition: it may only assign or remove **AcrPull**, and only for **service principals**. This lets `main.bicep` give the two managed identities AcrPull, and nothing else.
4. Creates the GitHub environments `staging`, `production` and `pr-preview`. Each one only deploys from `main`. It sets the secrets `AZURE_CLIENT_ID`, `AZURE_TENANT_ID` and `AZURE_SUBSCRIPTION_ID`, and the variables `AZURE_RESOURCE_GROUP`, `AZURE_LOCATION` and `AZURE_DEPLOY_ENABLED=true`.

Every deploy workflow is skipped while `AZURE_DEPLOY_ENABLED` is not `true`. Set it to `false` to pause all deployments.

## 2. First infrastructure deployment

Do this straight after the bootstrap. Until the infrastructure exists, a release fails at "Read the Azure resource names".

1. **Actions → main-infra → Run workflow**, with `what_if_only` ticked. Read the plan in the log.
2. Run it again with `what_if_only` cleared. It takes about 10 minutes.

From a terminal (for example, to try a branch before it merges):

```bash
export AZURE_RESOURCE_GROUP=Northwind365
infra/scripts/deploy-infra.sh --what-if
infra/scripts/deploy-infra.sh
```

After this, every push to `main` that changes `infra/**.bicep` runs main-infra (what-if, then deploy).

**The images are not part of the infrastructure.** The release pipeline sets them. `deploy-infra.sh` reads the image each slot runs now and passes it back to Bicep, so an infrastructure deployment never changes it. A what-if for an infrastructure-only change shows no image change. On the very first deployment, the slots start on a placeholder image. It may fail its health check until the first release.

## 3. First release

**Actions → main-build-and-deploy → Run workflow** (or push to `main`). It:

1. Publishes the WebUI and the MigrationService (`template-build.yml`, no secrets).
2. Builds the image `sha-<commit>` and pushes it to ACR.
3. Points the `staging` slot at it. The container runs the migrations, seeds an empty database, then starts the app. It waits until `/version.txt` shows the commit.
4. Runs `infra/scripts/smoke-test.sh` against staging.
5. Swaps staging into production. App Service warms the slot up on `/health` first.
6. Runs the smoke test against production.

If a push changes both infrastructure and code, the release waits for main-infra on the same commit.

## 4. Verify

The production URL is `https://app-northwind365-<suffix>.azurewebsites.net` (shown on the workflow run).

- `/` shows the marketing site, and "Try the live demo" opens `/app/`.
- `/version.txt` is the commit SHA.
- `/app/scalar/v1` shows the API reference.
- Log in at `/app/` as a seeded employee: `<firstname>.<lastname>@northwind`, password `Northwind1!`. The employee names are random. Register a new account if you don't have one.

## 5. Custom domain (northwind365.com)

Today northwind365.com is GitHub Pages (`SSWConsulting/Northwind365.Website`) behind Cloudflare. Keep Pages running until the new site is verified. The rollback is to put the DNS record back.

1. **Verify the domain.** In the portal, open the web app, then **Custom domains → Add custom domain**. It shows a `asuid` TXT value (the custom domain verification ID). In Cloudflare, add a TXT record `asuid` (and `asuid.www` if you want `www`) with that value. DNS only.
2. **Certificate.** In Cloudflare, **SSL/TLS → Origin Server → Create certificate** for `northwind365.com` and `*.northwind365.com`. Save it as a PFX with a password (`openssl pkcs12 -export -out origin.pfx -inkey origin.key -in origin.pem`). Upload it in the web app under **Certificates → Bring your own certificates (.pfx)**. Delete the local files afterwards.
3. **Add the hostname** in the web app (**Custom domains → Add**), validate it, and bind it with SNI SSL to the uploaded certificate.
4. **Switch DNS.** In Cloudflare, change the apex `northwind365.com` record to a CNAME (Cloudflare flattens it) to `app-northwind365-<suffix>.azurewebsites.net`, proxied. Do the same for `www` if used.
5. **SSL mode.** In Cloudflare, set **SSL/TLS → Overview** to **Full (strict)**. The Origin CA certificate is trusted by Cloudflare only, which is what we want.
6. **Check** `https://northwind365.com/`, `/app/`, `/version.txt` and a login.
7. **Rollback** at any time: point the record back at GitHub Pages.
8. When it has been fine for a few days:
   - Disable Pages on `SSWConsulting/Northwind365.Website` (Settings → Pages).
   - Archive that repository, with a note in its README that the site now lives in `SSWConsulting/Northwind365` (`src/MarketingSite`).
   - Set the homepage of `SSWConsulting/Northwind365` to `https://northwind365.com` (About → Website).

The custom domain is a manual setting. Bicep does not manage it, so a redeploy does not remove it. The Origin CA certificate lasts up to 15 years. Put its expiry date in the team calendar.

## Rollback

- **Fastest: swap back.** After a release, the previous version is still in the staging slot. Swap again:
  ```bash
  az webapp deployment slot swap -g Northwind365 -n app-northwind365-<suffix> --slot staging --target-slot production
  ```
- **Any earlier release:** **Actions → main-build-and-deploy → Run workflow** with `image_tag` = `sha-<full commit sha>` (from the ACR or an old run). It skips the build and releases that image through staging, the smoke test and the swap.
- **Database:** migrations are not rolled back. A rollback image runs against the newer schema, so migrations must be backward compatible (see Known limitations). Azure SQL point-in-time restore is the last resort.

## Cost

Roughly, in australiaeast at list prices (check the [pricing calculator](https://azure.microsoft.com/pricing/calculator/)):

- App Service P0v3 Linux, 1 instance: the largest item. Slots (staging and PR previews) share it at no extra cost.
- SQL Basic (5 DTU): a few dollars a month for each database, including each live PR preview.
- ACR Basic: a few dollars a month, with 10 GB included. Old `sha-*` images are not cleaned up yet.
- Log Analytics and Application Insights: small, capped at 1 GB a day.

To cut costs, lower `planSku` (slots need Standard or higher) or delete the resource group.

## Known limitations

- **Deploys sign users out.** Bearer tokens are protected by Data Protection keys that live in the container. Every deploy, restart or swap creates new keys. Persisting the keys (for example to the database) is a follow-up, and is needed before running more than one instance.
- **The app identity is the admin of its SQL server.** That keeps the setup simple (no `CREATE USER` step), but the app has more rights than it needs.
- **The demo data is public.** Anyone can register, and the documented demo logins can change data. Seeding refills an empty database only.
- **Migrations must be backward compatible.** Staging and production share the production database. Staging runs the new migrations a few minutes before the swap, while production still runs the old code.
- **Infrastructure and releases can race.** `deploy-infra.sh` reads the running images just before it deploys. A release that changes the staging image during an infrastructure deployment can be put back to the earlier image. The release's smoke test on production catches this. Re-run the release.

## Troubleshooting

| Symptom | Likely cause | Fix |
|---|---|---|
| `azure/login` fails with `AADSTS70021` / no matching federated identity | The job's OIDC subject has no federated credential. Every Azure job uses one of the environments `staging`, `production`, `pr-preview`. | Re-run `bootstrap.sh`. Check the job has `environment:` set and runs from `main`. |
| `AuthorizationFailed` on `roleAssignments/write` | The RBAC Administrator condition only allows AcrPull for service principals. | Expected for anything else. Assign other roles by hand. |
| Bicep: SKU not available, or quota exceeded | P0v3 or SQL Basic is not offered in the region or subscription. | Change `planSku` / `sqlDatabaseSku`, or use another region (`bootstrap.sh --location`). |
| Staging never shows the new version; the staging container log says `Login failed for user '<token-identified principal>'` | The SQL Entra admin `sid` does not match the managed identity (see "SQL admin sid" below). | In `infra/main.bicep`, change the default of `sqlAdminSidSource` to `'clientId'`. Merge it: the release deploys the infrastructure first, and the `administrators` child resource applies the change to both existing servers. |
| Log mentions a missing authentication provider for `Active Directory Managed Identity` | The image lacks the SqlClient Entra auth package. | Check `Microsoft.Data.SqlClient.Extensions.Azure` is referenced by Infrastructure. |
| Log says the database does not exist | `Database__CreateIfMissing=false` and the database is missing. | Run main-infra (production) or re-run `/deploy` (preview). Bicep creates databases. |
| Image pull fails (`unauthorized`) | AcrPull for the slot's identity is missing, or still propagating. | Wait 5 minutes and restart the slot. Check both identities have AcrPull on the registry. |
| Container restarts; `/health` times out | Migrations or seeding take longer than `WEBSITES_CONTAINER_START_TIME_LIMIT` (600 s). | Read the container log (`az webapp log tail -g <rg> -n <app> --slot staging`). |
| Swap fails on warm-up | The staging container does not answer `/health` with 200. | Fix staging first. The swap only happens after its smoke test passes. |
| `/app/scalar/v1` or OpenAPI links point at the wrong path | `ASPNETCORE_FORWARDEDHEADERS_ENABLED` or the `/app` path base. | Check the app settings in the portal match `modules/appSettings.bicep`. |
| Wrong image after an infra deploy | The infra/release race above. | Re-run main-build-and-deploy. |

**SQL admin sid.** Each SQL server's Entra admin is a user-assigned managed identity, and `main.bicep` puts the identity's principal (object) id in the admin's `sid`. Microsoft's doc [Create server with Microsoft Entra-only authentication enabled](https://learn.microsoft.com/azure/azure-sql/database/authentication-azure-ad-only-authentication-create-server) says "The sid is the Microsoft Entra Object ID for the user or group, and Application ID for applications" and "Managed identities and service principals are Applications", which points at the client id. Microsoft's own tooling uses the principal id: .NET Aspire's `Aspire.Hosting.Azure.Sql` (v17.0.0) sets `Sid = adminManagedIdentity.PrincipalId`, and so do the Azure Verified Module tests for `avm/res/sql/server`. We follow the tooling. If the first deployment shows the "Login failed" symptom above, switch `sqlAdminSidSource` to `clientId`.

Container logs: `az webapp log download -g <rg> -n <app> [--slot <slot>] --log-file logs.zip`, or `az webapp log tail`. The workflows print the tail of the logs when a deploy fails.

## PR previews

PR previews are added in a follow-up PR.
