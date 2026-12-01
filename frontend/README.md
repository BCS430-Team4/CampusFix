# CampusFix frontend

CampusFix uses SvelteKit and a same-origin ASP.NET Core API. PostgreSQL stores issues, coordinates, comments, assignments and photo references. The S3-compatible object store holds the uploaded images.

## Run locally

Install Node.js, the .NET 11 SDK and Task, then start Docker Desktop. Install the locked frontend dependencies from `frontend/` with `npm ci`. From the repository root, run `task dev` and open the frontend URL in the Aspire dashboard.

For a separate frontend terminal with the backend already running, use `task dev:frontend`. Vite proxies `/api` to the Aspire service URL, `CAMPUSFIX_API_URL`, or the default `http://localhost:5528`.

## Accounts and ticket access

Signup creates a student account. Login uses an ASP.NET Identity cookie. Each dashboard uses the role returned by `/api/users/me`; refreshing or opening a ticket link checks the current session. Staff roles are granted by an administrator. To bootstrap an administrator on an empty installation, supply the server's `Seed:AdminEmail` and `Seed:AdminPassword` settings.

Students can open campus reports from the map to read the issue description, status and location. They can add or remove one upvote per active ticket. At 5 votes the ticket reaches at least Medium priority, and at 10 it reaches at least High. Removing votes leaves its priority in place. Students can view report photos from the map. My tickets, editing and comments remain scoped to a student's own reports. Technicians see their assignments and open, unassigned issues. They can claim an available issue as themselves. Administrators manage assignments, urgency, closure and comments across tickets.

## Reports

The student form supports building, room, an optional map pin and up to four JPEG, PNG or WebP files of 5 MB each. Each pin records the estimate selected by the reporter. Ticket details display the stored coordinates and a gallery of the report photos. Attachment reads follow the same ticket access rules as the report. After an upload failure the form keeps the created ticket ID for retry.

Old browser-only photos and pins from the demo cannot be recovered from PostgreSQL. Keep the original browser data if you need those files. [Map picker behavior](docs/ticket-location.md)

## Verification and generated client

Run `npm test` from `frontend/` for frontend regression tests. Run `task check` and `task build` from the repository root for the Svelte checks and production builds.

After changing an endpoint, run `task gen` from the repository root. It exports the server's OpenAPI contract and regenerates `frontend/src/lib/api/generated.ts`. Application code goes through `$lib/api.ts`, which maps server responses into the display format used by the ticket screens.
