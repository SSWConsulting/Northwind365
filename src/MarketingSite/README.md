# Marketing site

The static marketing site for Northwind 365. It is served at the root of the site (`/`); the application is served under `/app`.

- Plain HTML, CSS and images. There is no build step.
- `404.html` is returned for any unknown path outside `/app`, so its asset URLs start at the site root.
- No inline scripts or `on...=` handlers: the pages are served with a `Content-Security-Policy` (`src/WebUI/Extensions/MarketingSiteExt.cs`) that blocks them. Put script in `js/` (the Google tag bootstrap is `js/analytics.js`) and update the policy if a page needs a new host. `tests/WebUI.IntegrationTests/Endpoints/Site/MarketingSiteFileTests.cs` checks this.
- The WebUI serves the copy in its build output, not this folder: an edit here shows only after the next build of `src/WebUI`. A file deleted here stays in `bin` until you clean the output.
- Imported from [SSWConsulting/Northwind365.Website](https://github.com/SSWConsulting/Northwind365.Website) at commit `cec7f7a11870d658702a6fd248a7a6eed20be8e2`. The history of the site before the import is in that repository.
