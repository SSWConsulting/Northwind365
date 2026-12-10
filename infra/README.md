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

Application Insights receives, from the server, requests, dependencies and logs and, from the browser, page views (one per router navigation, with the full URL including any query string), client errors (API errors with status and title only, never response bodies or validation errors; other JavaScript errors with their message and stack) and, with the SDK defaults, every XHR/fetch call (method, URL, status, duration; request and response headers and bodies are not recorded), and it adds `Request-Id`, `Request-Context` and `traceparent` headers to same-origin calls and sets the `ai_user` and `ai_session` cookies (the marketing page is tracked server-side by its requests, and keeps Google Analytics).

There are no secrets. The app reaches SQL and ACR with its managed identity. GitHub Actions logs in to Azure with OIDC.

### Files

| Path | What |
|---|---|
| `main.bicep`, `modules/` | Everything above except the PR previews. Deployment name `northwind365-main`. |
| `modules/appSettings.bicep` | The app settings of every slot, in one function. |
| `create-pr-environment.bicep` | One PR preview: its database and its slot. |
| `bootstrap/bootstrap.sh` | One-time setup of Azure and GitHub. |
| `scripts/` | The deploy steps. The workflows call them, and you can run them from a terminal. `azure-context.sh` finds the resource names in the resource group. |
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
4. Creates the GitHub environments `staging`, `production` and `pr-preview` if they do not exist, each deploying only from `main`. It does not change an environment that exists (apart from adding the `main` branch policy), so reviewers you add later stay. It sets the secrets `AZURE_CLIENT_ID`, `AZURE_TENANT_ID` and `AZURE_SUBSCRIPTION_ID`, and the variables `AZURE_RESOURCE_GROUP` and `AZURE_LOCATION`. It creates `AZURE_DEPLOY_ENABLED` as `false` if it does not exist, and never changes it after that.

Every deploy workflow except main-infra is skipped while `AZURE_DEPLOY_ENABLED` is not `true`. Set it to `false` to pause all deployments. main-infra runs only when someone starts it, so it ignores the variable: the first infrastructure deployment happens before the variable is turned on.

**Recommended: required reviewers on `production`.** Settings → Environments → `production` → Required reviewers. Then every job that changes production waits for one of them: the infrastructure job and the swap of each release (two approvals when a release changes the infrastructure), and every main-infra run.

## 2. First infrastructure deployment

Do this straight after the bootstrap, in this order. Deployments stay off until step 4.

1. **Actions → main-infra → Run workflow**, with `what_if_only` ticked. It runs the what-if only.
2. Read the plan in the log. Check the resource names, the SKUs and the role assignments.
3. Run it again with `what_if_only` cleared. It runs the what-if, then deploys. It takes about 10 minutes.
4. Turn deployments on: `gh variable set AZURE_DEPLOY_ENABLED --repo SSWConsulting/Northwind365 --body true`.
5. Release (next section).

From a terminal (for example, to try a branch before it merges):

```bash
export AZURE_RESOURCE_GROUP=Northwind365
infra/scripts/deploy-infra.sh --what-if
infra/scripts/deploy-infra.sh
```

After this, the release deploys the infrastructure itself (what-if, then deploy) before it touches staging, whenever an infrastructure input changed since the last successful release: anything under `infra/` except Markdown, `.github/.env`, or `main-build-and-deploy.yml`. If it cannot tell (no successful release yet, an API or git error), it deploys: the deployment is idempotent. Use main-infra for a what-if, or to deploy without a release.

**Check after the first release: does an infrastructure deployment restart the site?** Every infrastructure deployment writes the app settings of production and staging again, even unchanged. App Service restarts a site when its app settings change; whether it does so for an identical set is not verified. Run main-infra with `what_if_only` cleared and no change, then read the production container log (`az webapp log tail -g <rg> -n <app>`). If the container started again, every release that changes the infrastructure restarts production once (users are signed out, see Known limitations).

**The images are not part of the infrastructure.** The release pipeline sets them. `deploy-infra.sh` reads the image each slot runs now and passes it back to Bicep, so an infrastructure deployment never changes it. A what-if for an infrastructure-only change shows no image change. On the very first deployment, the slots start on a placeholder image. It may fail its health check until the first release.

## 3. First release

**Actions → main-build-and-deploy → Run workflow** (or push to `main`). It:

1. Publishes the WebUI and the MigrationService (`template-build.yml`, no secrets).
2. Deploys the infrastructure, if its inputs changed (`infra/scripts/infra-changed.sh`, see above).
3. Builds the image `sha-<commit>` and pushes it to ACR.
4. Points the `staging` slot at it. The container runs the migrations, seeds an empty database, then starts the app. It waits until `/version.txt` shows the commit.
5. Runs `infra/scripts/smoke-test.sh` against staging.
6. Swaps staging into production. App Service warms the slot up on `/health` first.
7. Runs the smoke test against production. If it fails, it swaps back once (`infra/scripts/swap-back.sh`), checks that production serves the previous commit on `/version.txt` and answers `/health`, and fails the run. The failed release stays in the staging slot for inspection. A rollback run (`image_tag`) never swaps back by itself: the run fails and says what to check (see Rollback).

**Never backwards.** Before it deploys anything (at the start of the infrastructure job, of the staging job and of the swap), a release checks with `infra/scripts/release-guard.sh` that the commit production runs is the commit being released or an ancestor of it (GitHub's compare API). If production runs a newer commit (an old run re-run after a newer release, say), the release stops with an error. If the GitHub API fails, it stops too: re-run it later. To go back on purpose, use a rollback (`image_tag`, see Rollback). Before the swap it also checks that staging is configured with exactly the image this run deployed, so re-running only the swap job after another release fails instead of swapping in something else.

**One at a time.** main-build-and-deploy and main-infra share the concurrency group `azure-production`, so an infrastructure deployment never overlaps a release, and a running release is never cancelled. GitHub keeps only one more run waiting in the group: when another run queues, the waiting one is cancelled.

**Two quick merges.** Merge A while a release runs, then merge B: B's release cancels A's waiting release and releases B, which contains A. Nothing is lost: the infrastructure check compares with the last *successful* release, not with A, so A's infrastructure changes are deployed with B. Running main-infra by hand while a release runs and another waits cancels the waiting release in the same way: re-run it from the Actions tab.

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

- **Automatic:** a release whose production smoke test fails swaps back by itself (see First release). A rollback run does not.
- **Fastest by hand: swap.** A swap exchanges the two slots, so first check what each one runs. The last run's final error says what happened, and each slot serves its commit:
  ```bash
  curl https://app-northwind365-<suffix>.azurewebsites.net/version.txt           # production
  curl https://app-northwind365-<suffix>-staging.azurewebsites.net/version.txt   # staging
  ```
  - After a **successful release**, staging holds the release before it: swapping puts that back.
  - After an **automatic swap back** (the run says "… so it was swapped back"), production already runs the previous release again and staging holds the *failed* one. Do not swap: that would put the failed release back in production. Fix forward, or use `image_tag` (below) to go back further.
  - After a **failed rollback** (the run says "Rollback to …"), production runs the rollback target and staging holds the version that ran before it. Swap if you want that version back.

  Then swap:
  ```bash
  az webapp deployment slot swap -g Northwind365 -n app-northwind365-<suffix> --slot staging --target-slot production
  ```
- **Any earlier release:** **Actions → main-build-and-deploy → Run workflow** with `image_tag` = `sha-<full commit sha>` (from the ACR or an old run). It skips the build and the infrastructure, and releases that image through staging, the smoke test and the swap. The commit must be in `main`'s history, or the run refuses it before it deploys anything. Both smoke tests are the commit's own `infra/scripts/smoke-test.sh` (`infra/scripts/rollback-smoke-test.sh` extracts the commit's whole `infra/scripts` folder from git and runs it from there), because an older release can rightly fail today's checks; a commit from before that script existed only gets a `/version.txt` and `/health` check, with a warning. It works even when the last infrastructure deployment failed: the workflows find the resources by type, not from that deployment's outputs.
  - **While a release runs**, a rollback you dispatch waits in the `azure-production` group: it is the one waiting run. If someone merges to `main` before it starts, that merge's release queues and cancels the rollback without a word (the run just shows as cancelled). Check that your rollback run started, and dispatch it again if it was cancelled, after that release finishes.
  - The next push to `main` releases `main` again, on top of the rollback. Revert or fix the bad change before merging anything else.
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
- **Infrastructure deployments from a terminal are not serialised.** `deploy-infra.sh` reads the running images, then writes them back minutes later. In GitHub Actions it only runs in the `azure-production` group, so no release can change an image meanwhile. From a terminal nothing stops a release running at the same time. The script reads both images again after the deployment and fails if either changed, but it cannot see a release that changed an image which the deployment then wrote back to the old one, and the release's smoke tests do not catch that either when the overwrite comes after them. Do not run `deploy-infra.sh` (without `--what-if`) while a release runs; check the Actions tab first.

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
| `deploy-infra.sh` fails with "image changed during the deployment" | Something changed a slot's image while the infrastructure deployed (see Known limitations). | Check which image each slot should run (`/version.txt`), then re-run main-build-and-deploy, or swap back. |
| "Read the Azure resource names" fails with "Expected one … found 0" | The infrastructure does not exist (or was deleted) in `AZURE_RESOURCE_GROUP`. | Run main-infra (section 2). Any other error there is the `az` error printed above it: a login or role problem. |
| A release ran but skipped "Deploy infrastructure" although `infra/` changed | Only Markdown changed, or the change was already in the last successful release. | Run main-infra by hand to deploy anyway. |

**SQL admin sid.** Each SQL server's Entra admin is a user-assigned managed identity, and `main.bicep` puts the identity's principal (object) id in the admin's `sid`. Microsoft's doc [Create server with Microsoft Entra-only authentication enabled](https://learn.microsoft.com/azure/azure-sql/database/authentication-azure-ad-only-authentication-create-server) says "The sid is the Microsoft Entra Object ID for the user or group, and Application ID for applications" and "Managed identities and service principals are Applications", which points at the client id. Microsoft's own tooling uses the principal id: .NET Aspire's `Aspire.Hosting.Azure.Sql` (v17.0.0) sets `Sid = adminManagedIdentity.PrincipalId`, and so do the Azure Verified Module tests for `avm/res/sql/server`. We follow the tooling. If the first deployment shows the "Login failed" symptom above, switch `sqlAdminSidSource` to `clientId`.

Container logs: `az webapp log download -g <rg> -n <app> [--slot <slot>] --log-file logs.zip`, or `az webapp log tail`. The workflows print the tail of the logs when a deploy fails.

## PR previews

Comment `/deploy` on a pull request to deploy it to its own preview. Comment `/deploy <sha>` (7 or more characters) to deploy only if the PR head is still that commit. The bot replies with the URL.

**Who can use it.** People with write access to the repository, on open PRs from a branch in this repository into `main`. Fork PRs are refused: their code never runs with Azure credentials. People with write access can also run **Actions → pr-deploy-command → Run workflow** with the PR number.

**Review the commit before you comment `/deploy`.** The preview runs that code in Azure, as the PR identity, on the production plan. Use `/deploy <sha>` if someone else may push to the branch: the run then refuses any other head.

**What it creates.** A slot `pr-<n>` on the web app, at `https://app-northwind365-<suffix>-pr-<n>.azurewebsites.net`. Also a database `northwind-pr-<n>` on the preview SQL server, seeded with demo data, and an image tag `pr-<n>-<sha7>`. The slot runs as the PR identity, which cannot reach the production database. `/deploy` again updates the same preview.

**How it stays safe** (`.github/workflows/pr-deploy-command.yml`):

1. `validate` uses [comment-command-gate](https://github.com/SSWConsulting/comment-command-gate). It checks the commenter's role and that the PR is open and from a branch in this repository. It also records the head commit at that moment.
2. `build` checks out that commit and publishes it. It is the only job that runs PR code. It has no secrets and a read-only token. It *can* write Actions cache entries (see "Caches" below).
3. `deploy` checks out `main`, not the PR. It reads the PR again first (`infra/scripts/pr-recheck.sh`): if the PR closed during the build, it removes the preview and stops; if the head moved on, it comments that it is not deploying the older commit and stops. Then it downloads the build output as data, packages it with `main`'s Dockerfile and deploys it with Bicep (`create-pr-environment.bicep`). It waits for `/version.txt` and runs the smoke test. It reads the PR once more before it comments the URL, so a PR that closed during the deployment is torn down at once.
4. If any job fails, `notify-failure` comments with a link to the run. `issue_comment` runs don't show in the PR's checks.

**Caches.** The build job runs PR code for an `issue_comment` event, so its cache scope is the default branch, and that code can get the runtime token and write Actions cache entries whatever the workflow says. The rule that keeps this harmless: **never restore an Actions cache in `template-build.yml` or in any job on the release path.** The release build restores none today. `build-and-test.yml`'s NuGet cache holds no secrets, but a `/deploy` build could poison it.

At most **3** previews run at once (`MAX_PR_SLOTS` in `.github/.env`). A fourth PR gets a "no free slot" comment. A PR that already has a preview can always redeploy.

**Shared, on purpose.** Every preview runs as the one PR identity, and that identity is the Entra admin of the one preview SQL server. Code in a preview can therefore read or change other previews' databases, and create a database on that server (at any size, and so at any cost) that no workflow removes. Only people with write access can deploy a preview, which is what limits this. The daily sweep fails with an error naming any database on the preview server that is not `master` or `northwind-pr-<n>`; it does not delete it. The stronger option, one SQL server and one identity per PR, was considered and not taken: it adds an identity, a role assignment and a server to every preview, for a demo whose previews only trusted people can start.

**Other residual risks.**

- Previews share the production plan: a busy or hostile preview takes CPU, memory and outbound connections (SNAT ports) from production.
- Previews write to the same Application Insights as production.
- Two PRs that deploy at the same moment can both pass the slot check, so the cap can be exceeded by one.
- Previews do not share the release's concurrency group, so a preview deployment, a close job or the sweep can change a slot of the web app while a release swaps or deploys the infrastructure. App Service may then answer `409 Conflict` ("another operation is in progress"). The release swap, the swap back, the preview deployment (`pr-env-up.sh`) and the slot delete (`pr-env-down.sh`) retry when the error says so (`retry_on_conflict` in `scripts/lib/common.sh`: 5 attempts, waiting 20, 40, 60 and 80 seconds); every other error fails at once. The error says so when it has `409` as a number of its own, "another operation is in progress", or the ARM error code `Conflict` (`(Conflict)`, `Code: Conflict`, `"code": "Conflict"`), not merely the word "conflict". A swap is not safe to run twice (the second undoes the first), and an error does not prove the failed attempt swapped nothing, so before each retry of a swap the slots' configured images are checked; they are also checked once when a swap fails for good (the last attempt, or an error that is not a conflict), and if the swap turns out to have gone through the step succeeds, so the production smoke test and the swap back still run. The release swap retries only while staging still runs this run's image and production does not; if production already runs it, the swap went through and the step succeeds without swapping again; anything else fails without swapping again. The swap back likewise treats production already running the previous release as done, retries only while staging still runs it, and otherwise fails. The preview deployment and the slot delete are safe to repeat and retry without a check. **This is not verified against Azure:** we have not seen which operations App Service refuses while another runs, nor the exact wording of the error. On the first real runs where a preview and a release overlap, look in the logs for "Another operation on the site is in progress" (the retry fired) and for a failure whose error mentions a conflict or a lock but did not retry: add its wording to the pattern in `retry_on_conflict`.

**Clean-up.**

- When a PR into `main` closes or merges, `pr-close-delete-env.yml` deletes its slot and database and removes its image tags. A PR retargeted away from `main` before it closes keeps its preview until the daily sweep: `pull_request_target` runs on the PR's base branch, and the `pr-preview` environment only accepts `main`, so the close job skips it. Run the workflow by hand (with the PR number) to remove such a preview at once, or the preview of an open PR.
- Every night, `daily-pr-preview-cleanup.yml` (`infra/scripts/pr-env-sweep.sh`) catches anything left over. It removes previews of closed PRs, old image tags of open PRs, and untagged images over a day old (only when every manifest has a `mediaType`, so an index can be ruled out, and at least one manifest shows a `sha-` release tag, so a listing that lost its tags cannot make every release image look untagged; before the first release it deletes no untagged image and warns). One PR that fails to clean up does not stop the others; the run fails at the end if anything failed.

From a terminal (after `eval "$(infra/scripts/azure-context.sh)"` and loading `.github/.env`):

```bash
infra/scripts/pr-env-down.sh 123                   # delete the preview of PR #123
GITHUB_REPOSITORY=SSWConsulting/Northwind365 infra/scripts/pr-env-sweep.sh
```

**Not tested before merge.** `issue_comment` workflows only run from `main`. After this merges, try `/deploy` on a throwaway PR, then close it and check the slot, the database and the tags are gone.

| Symptom | Fix |
|---|---|
| No reply to `/deploy` | The comment must be `/deploy`, or start with `/deploy` and a space or a new line. Check `AZURE_DEPLOY_ENABLED` is `true`. The gate (comment-command-gate at the pinned commit, `gate.sh`) replies to only two refusals: a commenter without write access, and a PR from a fork (or a deleted fork). It refuses without a reply when the PR is closed (after the role check, so a commenter with write access gets no reply on a closed PR), when the comment is on an issue, and when a GitHub API call in the gate fails; then the workflow posts nothing either. Look at Actions → pr-deploy-command. |
| "Not deploying `<sha>`: the PR head is now …" | Someone pushed while it built. Check the new commits, then comment `/deploy` again. |
| Daily sweep fails: "a database … that is not a PR preview's" | A database on the preview server that no PR owns. Find out who made it, then delete it by hand (the error has the command). |
| "needs write access" | Ask a maintainer to comment `/deploy`. |
| "No PR preview slot is free" | Close an old PR, or run pr-close-delete-env for it. |
| Preview shows "Login failed" | The same SQL `sid` issue as production (Troubleshooting). It affects the preview server too. |
