# BoringCMS repository instructions

## Project shape

- This is a .NET 10 solution (`GeekProject.BoringCms.slnx`) with nullable reference types and implicit usings enabled.
- `src/GeekProject.BoringCms` is the runtime Razor Class Library. Keep MVC integration, controllers, runtime content access, options, storage, view models, and default Razor views here.
- `src/GeekProject.BoringCms.Tools` is the build-time compiler. Keep Markdown discovery, front matter parsing, slug generation, rendering, asset copying, SQLite generation, and MSBuild packaging here.
- `samples/GeekProject.BoringCms.Sample` is the integration sample and owns its consuming app views and content.
- `tests/GeekProject.BoringCms.Tests` covers runtime behavior; `tests/GeekProject.BoringCms.Tools.Tests` covers compiler behavior.
- Preserve the central boundary: the Tools package compiles content, the CMS package serves compiled content, and the consuming ASP.NET application owns rendered views.
- Keep the runtime and compiler as separate package responsibilities. Compiler assemblies should not be deployed as application runtime dependencies.

## Content conventions

- Blog content belongs under `content/blog/<yyyy>/<MM>/<dd>/` and is served as `/blog/<slug>`; the date comes from the directory, not front matter.
- Documentation content belongs under `content/docs/`; directory structure maps to `/docs/...` routes.
- `index.md` represents its docs directory and has no `/index` URL. Docs `order` controls sibling navigation; missing order falls back to alphabetical order.
- Front matter requires `title`. `slug` and `draft` are optional; docs may also use `order`. There is no front-matter `date` field.
- Blog publish dates come from the year/month/day path. Last-modified dates come from Git, with filesystem mtime as the fallback.
- Keep content assets next to their Markdown source in an `assets/` directory and preserve relative links when compiling.
- Store slugs and relative content paths in SQLite, not full URLs. Compose route prefixes from runtime options.
- Structural content errors such as duplicate slugs or docs paths, invalid blog date directories, and invalid docs hierarchies should fail compilation clearly.

## Development workflow

- Build with `dotnet build GeekProject.BoringCms.slnx`.
- Run all tests with `dotnet test GeekProject.BoringCms.slnx`.
- Run the sample with `dotnet run --project samples/GeekProject.BoringCms.Sample`.
- A sample build compiles Markdown content and produces `site.db`; do not hand-edit generated databases or build output.
- Use `dotnet build -p:CmsRebuild=true` when a local rebuild must remove stale compiled records. CI/CD builds from a clean checkout and should not depend on pre-existing `site.db` files.
- `dotnet publish` must include the immutable `site.db` at the content root and compiled assets under `wwwroot`, but must not include compiler/tools assemblies.
- CI that needs Git-derived timestamps must use a full checkout (`fetch-depth: 0`).
- Use focused project or test commands while iterating, then run the solution-level build and tests for cross-project changes.

## Implementation guidance

- Prefer existing interfaces and project boundaries over introducing new abstractions.
- Preserve public APIs and existing naming unless the change requires otherwise. Use .NET PascalCase, including the `BoringCms` acronym casing.
- Keep SQLite runtime access read-only, shared, and pooled; the compiler owns database creation. Preserve schema-version compatibility checks and fail fast on mismatches.
- `AddBoringCms()` registers shared services. Blog and Docs are opt-in through `AddBlog()` and `AddDocs()`; `MapBoringCms()` should register only enabled module routes.
- Drafts are compiled but excluded from public access and navigation unless `IncludeDrafts` is enabled in Development. Do not make draft preview production behavior.
- Route prefixes, database paths, asset targets, and default-view behavior are configurable. Host application Razor views override RCL defaults; `UseDefaultViews = false` requires the host view to exist.
- Raw HTML in compiled Markdown is trusted because content authors are trusted repository contributors. Preserve `@Html.Raw` only for this compile-time content boundary; add sanitization before accepting untrusted content.
- When changing compiler behavior, test slug generation, front-matter defaults, dates, asset rewriting, duplicates, drafts, docs hierarchy/navigation, rebuilds, and incremental compilation. When changing runtime behavior, test route composition, 404 behavior, schema mismatches, read-only access, publish output, and view overrides.
- Keep changes focused and avoid unrelated formatting or generated-file changes.
