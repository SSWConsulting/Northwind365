# Deploy to Azure App Service as one container with GitHub Actions and Bicep

- Status: accepted
- Deciders: Northwind 365 maintainers
- Date: 2026-12-10
- Tags: azure, deployment, github-actions, bicep, app-service

## Context and Problem Statement

Northwind 365 had no deployment. The marketing site (`SSWConsulting/Northwind365.Website`) was a separate static site on GitHub Pages. Now the repository holds both: the marketing site at `/` and the application under `/app`, served by the WebUI. The AppHost could publish to Azure through Aspire, but nothing ran it, and it gave us no staging, no smoke test and no PR previews.

How should a public reference application deploy to Azure, so that releases are safe, PR previews are possible, and no secret lives in the repository?

## Decision Drivers

- The repository is public: PR code from anyone must never run with Azure credentials
- No long-lived secrets: no publish profiles, client secrets or SQL passwords
- A release must be tested before users see it, and be easy to roll back
- Follow SSW.Website's proven Azure pattern where it works, and fix its known flaws
- Low running cost for a demo
- An admin sets it up once with a script; everything else is in the repository

## Considered Options

1. Keep the Aspire AppHost publish path (`aspire deploy` to Azure App Service)
2. One container on Azure App Service, deployed by GitHub Actions with Bicep (SSW.Website's pattern)
3. Azure Container Apps
4. Code deployment (zip deploy) to App Service without a container

## Decision Outcome

Chosen option: "One container on Azure App Service, deployed by GitHub Actions with Bicep", because it gives us slots (staging swap and PR previews) and an image we can test before production, and the team already runs SSW.Website this way.

How it works:

- **Image.** `dotnet publish` runs on the runner. The `Dockerfile` only copies the publish output onto the ASP.NET runtime image. The container's entrypoint runs the MigrationService, then starts the web app, so a failed migration fails the health check and is never swapped in. Tags are immutable: `sha-<commit>` for releases, `pr-<n>-<sha7>` for previews.
- **Infrastructure.** `infra/main.bicep`: ACR Basic, a Linux P0v3 plan, the web app with a permanent `staging` slot, Log Analytics and Application Insights, and two SQL servers with Entra-only authentication. Two user-assigned identities: one for production and staging, one for all PR previews. Each identity pulls from ACR and is the Entra admin of its own SQL server, so PR code can never reach production data. One Bicep function sets the app settings of every slot. The workflows find each resource in the resource group by type and by the name `main.bicep` gives it, so nothing environment-specific is committed and a failed deployment (which has no outputs) does not block a release or a rollback.
- **Images belong to the release, not the infrastructure.** Bicep must send a `linuxFxVersion`, so `deploy-infra.sh` passes back the image each slot runs now. An infrastructure deployment never changes the running image.
- **Release.** `main-build-and-deploy.yml`: build → infrastructure (when its inputs changed since the last successful release) → image → staging → smoke test → swap → smoke test production, swapping back if that fails. Rollback is the same workflow with an earlier image tag.
- **Infrastructure changes.** The release deploys them, before staging. `main-infra.yml` runs a what-if, or a what-if then a deployment, by hand. Both workflows share one concurrency group, so an infrastructure deployment never overlaps a release. `pr-main-infra-check.yml` builds and lints the Bicep on PRs, with no Azure login.
- **PR previews.** `/deploy` on a PR, gated by `SSWConsulting/comment-command-gate`. The PR code is built in a job with no secrets and a read-only token. A separate trusted job packages it with the default branch's Dockerfile and deploys it to a `pr-<n>` slot with its own database. Closing the PR deletes the slot, the database and the image tags.
- **Credentials.** GitHub Actions logs in with OIDC. The federated credentials are fixed to three GitHub environments (`staging`, `production`, `pr-preview`), each limited to `main`. The service principal has Contributor, AcrPush and AcrDelete on the resource group only, plus RBAC Administrator limited by a condition to assigning AcrPull to service principals.
- **Setup.** `infra/bootstrap/bootstrap.sh` (run once by an admin) and the runbook in `infra/README.md`.

This replaces the Aspire AppHost publish path. The AppHost becomes local orchestration only (a separate PR removes its Azure publish settings).

### Consequences

- ✅ Every release is tested on staging with the production configuration before the swap, and rollback is a swap or an earlier tag
- ✅ No secrets in the repository or in GitHub apart from three IDs; SQL and ACR use managed identities
- ✅ PR code never runs with Azure credentials or a write token in GitHub Actions
- ❌ PR code can write Actions cache entries: the `/deploy` build runs it for an `issue_comment` event, whose cache scope is the default branch, and code in a job can get the runtime token whatever the workflow says. So no job on the release path, `template-build.yml` included, may restore an Actions cache. `build-and-test.yml`'s NuGet cache holds no secrets, but a `/deploy` build could poison it
- ❌ All PR previews share one identity and one preview SQL server, and that identity is the server's admin: a preview can read or change other previews' databases, or create a database that nothing removes (a cost exposure). Only people with write access can deploy a preview; the daily sweep reports any stray database. One server and one identity per PR is the stronger option, not taken
- ❌ Previews run on the production plan (CPU, memory, SNAT ports) and write to the production Application Insights, and two simultaneous `/deploy`s can exceed the slot cap by one
- ✅ The whole setup is in the repository and reviewable; an admin needs one script
- ❌ Staging and production share the production database, so migrations must be backward compatible between the staging start and the swap
- ❌ Data Protection keys live in the container, so every deploy signs users out, and the app cannot scale past one instance until the keys are persisted
- ❌ The app identity is the admin of its SQL server: simpler, but more rights than the app needs
- ❌ The demo is public: anyone can register, and the demo logins can change data
- ❌ The slots share one P0v3 instance, so a busy PR preview can slow production; the number of PR slots is capped at 3
- ❌ Nothing can be tested before the first deployment; the runbook lists what to check
- ❌ One service principal serves all three environments (`staging`, `production`, `pr-preview`), so every job that logs in to Azure, including the PR preview jobs, has Contributor (and AcrPush, AcrDelete, the limited RBAC Administrator) on the whole resource group. We accept this. A separate, narrower principal for previews would not isolate much: PR slots are child resources of the production web app, run on its plan and pull from its registry, so a principal that can deploy a slot can reach production too. What limits the risk: each environment's federated credential only works for jobs from `main` (environment branch policy); actions are pinned to commit SHAs; PR code never runs in a job with Azure credentials (it is built in a job with no secrets, and the trusted job only copies its output into an image with `main`'s COPY-only Dockerfile). Real isolation would need a separate preview web app, plan and registry, with their own principal


## Pros and Cons of the Options

### Keep the Aspire AppHost publish path

- ✅ Already in the template; one command
- ❌ No staging slot, swap or smoke test in the generated deployment
- ❌ No PR previews
- ❌ Ties the deployment to Aspire's publisher output, which changes between Aspire versions

### One container on App Service with GitHub Actions and Bicep

- ✅ Slots give a staging swap and cheap PR previews on the same plan
- ✅ The same pattern as SSW.Website, so the team knows it
- ✅ The image tested on staging is the image in production
- ❌ More files to maintain (Bicep, scripts, workflows)
- ❌ A P0v3 plan costs more than a Basic plan (Basic has no slots)

### Azure Container Apps

- ✅ Scales to zero; revisions for blue-green
- ❌ No slots: PR previews need a container app each
- ❌ The team has no Container Apps deployments to copy from

### Zip deploy to App Service without a container

- ✅ No registry
- ❌ The migration step needs another mechanism (a WebJob or a release step with SQL access from the runner)
- ❌ Building and packaging PR code safely is harder without a separate trusted packaging step

## Links

- Runbook: [infra/README.md](../../infra/README.md)
- [SSW.Website infrastructure](https://github.com/SSWConsulting/SSW.Website/tree/main/infra)
- [comment-command-gate](https://github.com/SSWConsulting/comment-command-gate)
- [Delegate Azure role assignment management with conditions](https://learn.microsoft.com/azure/role-based-access-control/delegate-role-assignments-examples)
