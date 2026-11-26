# Technical Decisions

This document explains **every** technical decision in the Personal Finance Manager project — what was chosen, why, what the alternatives were, and what we gave up. It is written to be understandable without a deep programming background, but each section also contains the precise technical detail.

**How each decision is written:**

- **Status** — `Done` (already in the code), `Planned` (agreed, not yet built), or `Open` (still being decided).
- **In plain words** — the idea, explained simply.
- **Technical detail** — exactly what is done in the code and how it works.
- **Alternatives** — what else could have been done.
- **Trade-offs** — what we lose by choosing this.

Decisions are numbered (`D-01`, `D-02`, ...) so they can be referenced from code comments and from each other. When a decision changes, the old text is not deleted — it is marked as replaced and the change is recorded in the [change log](#change-log) at the end.

---

## Contents

1. [Platform and architecture](#1-platform-and-architecture)
2. [Existing code, explained line by line](#2-existing-code-explained-line-by-line)
3. [Repository and tooling](#3-repository-and-tooling)
4. [Authentication and users](#4-authentication-and-users)
5. [Database design](#5-database-design)
6. [Web layer: controllers, views, forms](#6-web-layer-controllers-views-forms)
7. [Security](#7-security)
8. [Reports and charts](#8-reports-and-charts)
9. [Money, dates, and languages](#9-money-dates-and-languages)
10. [Scope](#10-scope)
11. [Testing](#11-testing)
12. [Later decisions (D-70 onwards)](#12-later-decisions-d-70-onwards)
13. [Glossary](#13-glossary)
14. [Change log](#change-log)

---

## 1. Platform and architecture

### D-01 · ASP.NET Core MVC as the web framework
**Status:** Done

**In plain words.** The application is a website where the server builds each page and sends finished HTML to the browser. MVC stands for *Model–View–Controller*, a way of splitting the code into three jobs:
- the **Model** is the data (a transaction, a category),
- the **View** is the page template that displays it,
- the **Controller** receives the user's request ("show my transactions"), gets the data, and picks the view.

Keeping these apart means each piece stays small and easy to understand.

**Technical detail.** The web project uses `Microsoft.NET.Sdk.Web`. `Program.cs` calls `AddControllersWithViews()`, which registers MVC controllers and the Razor view engine. Requests are routed with the conventional pattern `{controller=Home}/{action=Index}/{id?}`, so `/Transactions/Edit/5` calls the `Edit` method on `TransactionsController` with `id = 5`.

**Alternatives.**
- *Razor Pages* — one file per page instead of controllers. Good for simple sites, but less structured once a section has many actions (list, create, edit, delete, filter).
- *Blazor* — interactive C# in the browser. Powerful, but more complex: it adds component lifecycles, plus either SignalR connections or a WebAssembly download.
- *A separate front end (React/Angular) + Web API* — two applications to build, run, and secure. That's a lot of overhead for a project this size.

**Trade-offs.** Pages reload on each action instead of updating in place. For a finance organizer this is perfectly acceptable, and it keeps the project simple and predictable.

---

### D-02 · .NET 10
**Status:** Done

**In plain words.** .NET is the platform the C# code runs on. Version 10 is the newest version with *long-term support*, meaning Microsoft fixes bugs and security problems in it for three years.

**Technical detail.** Both projects target `net10.0` (`<TargetFramework>net10.0</TargetFramework>`). .NET 10 was released in November 2025 as an LTS release, supported until November 2028.

**Alternatives.** .NET 8 (an older LTS release, supported until November 2026, i.e. it expires soon) or .NET 9 (a short-term release).

**Trade-offs.** None meaningful: it is the current, best-supported version.

---

### D-03 · Two projects: `Data` and `Web`
**Status:** Done

**In plain words.** The solution is split into two parts. `PersonalFinanceManager.Data` knows about the database and nothing about websites. `PersonalFinanceManager.Web` is the website, and it *uses* the Data project. This works like separating a library's storage room from its reading room: each can change without disturbing the other.

**Technical detail.**
- `PersonalFinanceManager.Data` is a class library (`Microsoft.NET.Sdk`). It contains the entity classes, `AppDbContext`, and the EF Core migrations.
- `PersonalFinanceManager.Web` references it with `<ProjectReference Include="..\PersonalFinanceManager.Data\PersonalFinanceManager.Data.csproj" />`.
- Dependencies point one way only: Web → Data. The Data project cannot reference Web types, which forces a clean boundary.

**Alternatives.**
- One single project: simpler at first, but the database code and page code get mixed.
- More layers, such as a separate "Services" or "Domain" project: useful in large systems, but overkill here.

**Trade-offs.** Two projects need slightly more setup. For example, EF commands need `--project` and `--startup-project` arguments (see D-15).

---

### D-04 · SQLite as the database
**Status:** Done

**In plain words.** SQLite is a database stored in a single file (`finance.db`). It needs no installation and no server running in the background. Anyone who clones the project can run it immediately, which is ideal for development and for presenting the project.

**Technical detail.**
- The provider package is `Microsoft.EntityFrameworkCore.Sqlite`.
- `Program.cs` configures it with `options.UseSqlite(connectionString)`.
- The connection string, `Data Source=finance.db`, comes from `appsettings.json` (see D-13).

**Alternatives.**
- *SQL Server / PostgreSQL / MySQL*: full database servers, better for many simultaneous users, but each developer must install and run one.
- *In-memory database*: data disappears when the app stops.

**Trade-offs.**
- SQLite handles many readers but only one writer at a time. That's fine for a personal app, not for thousands of concurrent users.
- SQLite has no true `decimal` type (see D-40 and D-50).
- Switching later is cheap: because all access goes through EF Core, moving to PostgreSQL or SQL Server is mostly a matter of changing the provider package, the `Use...()` call, and regenerating migrations.

---

### D-05 · Entity Framework Core as the data access layer (ORM)
**Status:** Done

**In plain words.** Instead of writing SQL by hand, we write C# classes (like `Wallet`) and let Entity Framework Core translate between those objects and database tables. Writing `context.Wallets.Where(w => w.Name == "Cash")` in C# becomes a SQL `SELECT ... WHERE` automatically.

**Technical detail.**
- EF Core is an Object-Relational Mapper.
- `AppDbContext` (derived from `DbContext`) represents a session with the database.
- Each `DbSet<T>` property represents a table.
- LINQ queries are translated to SQL by the provider.
- EF Core *tracks changes* to the entities it loads, so a single `SaveChanges()` call writes them all.
- Using parameterized queries, which EF does automatically, also protects against SQL injection (see D-60).

**Alternatives.**
- *Dapper* (a micro-ORM): you write SQL yourself and it maps results. Faster, but more code and no migrations.
- *Raw ADO.NET*: full control, a lot of repetitive code.

**Trade-offs.** EF hides the SQL, so a careless query can be inefficient. That's negligible at this data size.

---

### D-06 · Code-first with migrations
**Status:** Done

**In plain words.** The database structure is described in C# classes, and the database is built from them. Each time the classes change, we generate a **migration**: a small, versioned script that updates the database. This is version history for the database's shape, the same way Git is for code.

**Technical detail.**
- Migrations live in `PersonalFinanceManager.Data/Migrations/`. Each one has three parts:
  - an `Up()` method, which applies the change,
  - a `Down()` method, which undoes it,
  - a `.Designer.cs` snapshot.
- `AppDbContextModelSnapshot.cs` is EF's record of the current model. It is compared against the classes to work out what the next migration must contain.
- The existing migration is `20261007184716_InitialCreate`. The number is a timestamp, so migrations sort in order.

**Alternatives.**
- *Database-first*: design tables in a database tool, then generate classes from them.
- `EnsureCreated()`: builds the database directly from the model, but can't evolve it later (see D-46).

**Trade-offs.** Migrations must be kept in sync and committed. If two developers create migrations in parallel, they must be merged carefully. With one developer this isn't an issue.

---

### D-07 · Pinned, matching package versions (10.0.12)
**Status:** Done

**In plain words.** All Microsoft packages in the project use exactly the same version number. Mixing versions of the same family of libraries can cause confusing errors, and an exact version means everyone who builds the project gets the identical libraries.

**Technical detail.**
- Every EF Core and ASP.NET Core Identity package is set to `Version="10.0.12"`.
- Floating versions such as `10.0.*` were deliberately avoided. They make builds non-reproducible, because two builds a week apart could use different code.
- Updating is a deliberate act: change all of the version numbers together, then rebuild and test.

**Alternatives.**
- *Floating versions*: automatic patch updates, but less predictable.
- *Central Package Management* (`Directory.Packages.props`): one place for all versions. Worth considering if the number of packages grows.

**Trade-offs.** Security patches are not picked up automatically. Someone has to bump the version.

---

### D-08 · `PrivateAssets="all"` on design-time packages
**Status:** Done

**In plain words.** Some packages are only needed while *developing*, for example the tools that generate migrations. This setting marks them as "for building only", so they aren't shipped with the running application or passed on to other projects.

**Technical detail.**
- `Microsoft.EntityFrameworkCore.Design` and `Microsoft.EntityFrameworkCore.Tools` are referenced with `<PrivateAssets>all</PrivateAssets>`, which stops them from flowing transitively to projects that reference this one.
- `<IncludeAssets>runtime; build; native; contentfiles; analyzers; buildtransitive</IncludeAssets>` keeps their build-time pieces available. `dotnet ef` needs these to run against the project.
- The Design package is also referenced from the Web project, because `dotnet ef` uses the *startup project* (Web) to build and configure the `DbContext` (see D-15).

**Alternatives.** Referencing them normally. That works too, but leaks design-time code into the app.

**Trade-offs.** None.

---

## 2. Existing code, explained line by line

### D-09 · Nullable reference types and implicit usings
**Status:** Done

**In plain words.** C# can warn us at compile time when a value might be missing (`null`) and we forget to check for it. That's one of the most common causes of crashes in C# programs. We turned this checking on. A second setting automatically includes the most commonly used `using` lines, so files are shorter.

**Technical detail.**
- `<Nullable>enable</Nullable>`: reference types such as `string` are non-nullable by default. To allow `null` you must write `string?`. The compiler warns when a non-nullable value could end up `null`.
- `<ImplicitUsings>enable</ImplicitUsings>` adds global usings for `System`, `System.Linq`, `System.Collections.Generic`, `System.Threading.Tasks`, and others (plus ASP.NET Core namespaces in the Web project).

How this shows up in our entities:
- `public string? Description { get; set; }` means the description is optional. EF Core maps it to a `NULL`-able column.
- `public string Name { get; set; } = null!;` means the name is required, so EF creates a `NOT NULL` column. The `= null!` part tells the compiler "trust me, this will be set". EF fills it when loading from the database, and the form fills it when creating. Without it the compiler would warn that a non-nullable property isn't initialised.
  - *Alternative used in newer code:* the `required` keyword (`public required string Name { get; set; }`) makes the compiler force every `new Wallet { ... }` to set `Name`. We may use `required` for new entities. Both styles produce the same database column.

**Trade-offs.** A few more question marks and the occasional `null!`, in exchange for catching a whole class of bugs before running the program.

---

### D-10 · Entity classes: `Account` and `Category` (original form)
**Status:** Replaced 2026-10-22. `Account.cs` was deleted and the classes were rewritten as `Wallet`, `Category` and `Transaction` (D-30, D-32, D-34). The text below describes the original code and is kept for reference; the general rules (conventions, type mapping) still apply.

**In plain words.** Each entity class describes one kind of thing we store. Each property becomes a column, and each object becomes a row.

**Technical detail.** EF Core follows *conventions*, so little configuration is needed:
- A property named `Id` (or `<ClassName>Id`) is the **primary key**.
- For an `int` key, SQLite generates the value automatically. That's the `Sqlite:Autoincrement` annotation in the migration.
- C# types map to SQLite storage types:
  - `int` → `INTEGER`
  - `string` → `TEXT`
  - `decimal` → `TEXT` (see D-40)
- Get/set auto-properties (`{ get; set; }`) let EF read and write the values.

Current `Account`: `Id`, `Name`, `Description?`, `Balance`. Current `Category`: `Id`, `Name`, `Description?`.

**Planned change:** `Account` is renamed to `Wallet` in phase 1 (D-73). This section describes the code as it exists today, so it keeps the old name.

---

### D-11 · `AppDbContext`
**Status:** Done; rewritten 2026-10-22. The code block below is the original version. The current one:
- inherits from `IdentityDbContext<ApplicationUser>` (D-21);
- exposes `Wallets`, `Categories` and `Transactions`;
- configures relationships, delete rules, indexes and seed data in `OnModelCreating` (D-32, D-33, D-34, D-37);
- uses a C# 12 **primary constructor** (changed 2026-10-23):
  ```csharp
  public class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<ApplicationUser>(options)
  ```
  It does exactly what the separate constructor below does (receives the options and passes them to the base class); it's just shorter.

**In plain words.** `AppDbContext` is the single doorway between the application and the database. Code that wants data asks the context; the context talks to SQLite.

**Technical detail.**
```csharp
public class AppDbContext : DbContext
{
    public DbSet<Account> Account { get; set; }
    public DbSet<Category> Category { get; set; }
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }
}
```
- **`DbSet<T>` properties**: each one exposes a table for querying and saving. By convention, the table name is the property name, which is why the current tables are called `Account` and `Category`.
- **The constructor taking `DbContextOptions<AppDbContext>`**: the context doesn't decide *which* database it uses. It receives that configuration from outside, through **dependency injection** (see D-12). This keeps the Data project independent of the connection string and makes it possible to use a different database in tests.
- **`: base(options)`** passes those options to EF's own `DbContext` class.

Planned changes (phase 1):
- Inherit from `IdentityDbContext<ApplicationUser>` instead (see D-21).
- Rename `Account` to `Wallet` (D-73), and rename the sets to plural (`Wallets`, `Categories`, `Transactions`). That's the common .NET convention, and it reads naturally in queries (`context.Transactions.Where(...)`).
- Add an `OnModelCreating` override for configuration that conventions can't express: indexes, delete behaviour and seed data.

---

### D-12 · `Program.cs`: application startup
**Status:** Done; extended 2026-10-23 with Identity, Razor Pages, the anti-forgery filter, the fallback policy and startup migrations (D-20, D-46, D-61, D-62). The table below describes the original lines; the additions are explained in those decisions.

**In plain words.** `Program.cs` runs once when the website starts. It builds the application in two stages:
1. It registers the *services* the app needs (MVC, the database, and later login).
2. It sets up the *pipeline*: the steps every web request passes through, in order.

**Technical detail, line by line:**

| Code | What it does |
|---|---|
| `WebApplication.CreateBuilder(args)` | Creates the builder. It loads configuration (`appsettings.json`, `appsettings.{Environment}.json`, environment variables, command-line args), sets up logging, and creates the dependency-injection container. |
| `builder.Services.AddControllersWithViews()` | Registers MVC: controllers, model binding, validation, and the Razor view engine. |
| `builder.Configuration.GetConnectionString("DefaultConnection")` | Reads `ConnectionStrings:DefaultConnection` from configuration (`Data Source=finance.db`). |
| `builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite(connectionString))` | Registers `AppDbContext` in dependency injection with a **scoped** lifetime: one instance per web request, disposed at the end of the request. Any controller that asks for an `AppDbContext` in its constructor receives one. |
| `builder.Build()` | Freezes the service registrations and creates the app. |
| `if (!app.Environment.IsDevelopment()) { UseExceptionHandler("/Home/Error"); UseHsts(); }` | In production, errors show a friendly error page instead of a stack trace, and HSTS tells browsers to use HTTPS only for this site (30 days by default). In development we *want* the detailed error page, so neither is enabled. |
| `app.UseHttpsRedirection()` | Redirects `http://` requests to `https://`. |
| `app.UseRouting()` | Matches the request URL to an endpoint (a controller action). |
| `app.UseAuthorization()` | Enforces `[Authorize]` rules on the matched endpoint. *Planned:* `app.UseAuthentication()` must be added **before** this line, so the app knows who the user is before it checks what they're allowed to do. |
| `app.MapStaticAssets()` | Serves files from `wwwroot` (CSS, JS, images). This is the .NET 9+ replacement for `UseStaticFiles()`: it adds build-time compression and fingerprinted URLs for better caching. |
| `app.MapControllerRoute(...).WithStaticAssets()` | Defines the default URL pattern (D-01). `WithStaticAssets()` lets views resolve fingerprinted asset URLs. |
| `app.Run()` | Starts the web server and blocks until shutdown. |

**Why the order matters.** Middleware runs top to bottom for every request. For example, authorization must run after routing (it needs to know which endpoint was matched) and after authentication (it needs to know who the user is).

---

### D-13 · Configuration in `appsettings.json`
**Status:** Done

**In plain words.** Settings that might differ between computers, such as where the database file is, live in a settings file instead of the code. Changing them doesn't require recompiling.

**Technical detail.**
- `appsettings.json` holds the connection string, logging levels, and `AllowedHosts`.
- `appsettings.Development.json` overrides values when `ASPNETCORE_ENVIRONMENT=Development`. That variable is set in `Properties/launchSettings.json` for both launch profiles.
- `Data Source=finance.db` is a **relative path**, resolved against the process's working directory. When launched from the IDE or with `dotnet run --project PersonalFinanceManager.Web`, that's the Web project folder, so `finance.db` is created there.
  - *Possible improvement:* resolve it against `builder.Environment.ContentRootPath` so the location never depends on where the app was started from.

**Note.** `appsettings.Development.json` is listed in `.gitignore`, but it was committed before that rule existed, so Git still tracks it. It currently contains no secrets. Secrets (if any are ever needed) should go in **User Secrets** (`dotnet user-secrets`), which are stored outside the repository.

---

### D-14 · Launch profiles and ports
**Status:** Done

**Technical detail.** `Properties/launchSettings.json` defines two profiles:
- `http`: `http://localhost:5065`
- `https`: `https://localhost:7153` and `http://localhost:5065`

Both set `ASPNETCORE_ENVIRONMENT=Development`. This file is only used for local development; it isn't used when the app is published. HTTPS locally uses the .NET development certificate (`dotnet dev-certs https --trust`).

---

## 3. Repository and tooling

### D-15 · EF Core CLI as a *local* tool (`dotnet-tools.json`)
**Status:** Done

**In plain words.** The command that creates migrations, `dotnet ef`, is installed *for this project* rather than globally on one computer. Anyone who clones the repository runs `dotnet tool restore` once and gets exactly the same version.

**Technical detail.**
- `dotnet-tools.json` at the repository root is a **tool manifest**. It lists `dotnet-ef` version `10.0.12`, matching the EF packages (D-07).
- `"rollForward": false` means that exact version is used.
- Typical commands:
  ```bash
  dotnet tool restore
  dotnet ef migrations add <Name> --project PersonalFinanceManager.Data --startup-project PersonalFinanceManager.Web
  dotnet ef database update     --project PersonalFinanceManager.Data --startup-project PersonalFinanceManager.Web
  ```
- `--project` is where the migrations and `DbContext` live (Data).
- `--startup-project` is the app that knows *how to configure* the context: Web, because it holds the connection string and the `AddDbContext` call. `dotnet ef` builds and starts the Web host to obtain the configured `AppDbContext`.

- The manifest also lists `dotnet-aspnet-codegenerator` version `10.0.2` (added 2026-10-22, see D-71). It's the tool that **scaffolds** (copies into our project as editable files) the Identity pages:
  ```bash
  dotnet aspnet-codegenerator identity --project PersonalFinanceManager.Web --files "Account.Register"
  ```
  Scaffolding also needs two packages in the Web project. Both were added on 2026-10-23, when the Register page was scaffolded:

  | Package | Version | Why |
  |---|---|---|
  | `Microsoft.VisualStudio.Web.CodeGeneration.Design` | 10.0.2 | Contains the page templates the tool copies |
  | `Microsoft.EntityFrameworkCore.Tools` | 10.0.12 | The tool refuses to run without it in the Web project (it's already in Data) |

  - **Development only.** Both are marked `PrivateAssets="all"` (D-08). The scaffolded pages don't depend on them, and they are not part of the running application.
  - **`IncludeAssets` gotcha.** `CodeGeneration.Design` must **not** have the `<IncludeAssets>…</IncludeAssets>` line that the EF packages use. That line leaves out `compile`, and the tool then reports the package as missing ("Add Microsoft.VisualStudio.Web.CodeGeneration.Design package to the project").
  - **Known warning.** `CodeGeneration.Design` pulls in `NuGet.Packaging` and `NuGet.Protocol` 6.12.1, which trigger build warning `NU1901` (a known *low*-severity vulnerability, GHSA-g4vj-cjjj-v7hg). It only affects the development tool, not the app.
  - **Removed at the end.** After the last Identity pages are scaffolded (phase 9, D-74), both package references are deleted from `PersonalFinanceManager.Web.csproj`, which also removes the warning. If scaffolding is needed again later, they are re-added with `dotnet add package`.
  - **What the tool gets wrong.** Even with `--dbContext PersonalFinanceManager.Data.AppDbContext`, it didn't recognise our existing context. It generated three things, all removed again immediately:
    - a second `AppDbContext` for SQL Server in `Areas/Identity/Data/`,
    - an `AppDbContextConnection` SQL Server connection string in `appsettings.json`,
    - an extra `using` line in `Program.cs`.

    It also wrote the page for `IdentityUser` instead of `ApplicationUser`, and the copied page lacks `[AllowAnonymous]` (D-62). **Check `git status` after every scaffolding run** and undo these changes.

**Alternatives.**
- A global install (`dotnet tool install -g dotnet-ef`): works, but versions can differ between machines.
- Rider's built-in EF Core UI: convenient, but it uses the same tool underneath.

---

### D-16 · A single `.gitignore` at the repository root
**Status:** Done

**In plain words.** Git should only store files that people write, not files that the computer generates or that are personal to one person's setup. Previously, the ignore file sat inside the Web project, so it didn't apply to the Data project or the IDE folder. It was moved to the root, where it covers everything.

**Technical detail.**
- Moved with `git mv PersonalFinanceManager.Web/.gitignore .gitignore`.
- Files that were already tracked but should be ignored were removed from Git **without deleting them from disk**, using `git rm -r --cached`. This covered:
  - `*/obj/`: build output. It's regenerated on every build, differs per machine, and caused constant merge conflicts.
  - `.idea/`: Rider's workspace settings (window layout, local data-source paths). They're personal to each machine.
  - `PersonalFinanceManager.sln.DotSettings.user`: per-user Rider settings (matched by `*.user`).
- Other notable rules:
  - `bin/` (compiled output)
  - `*.db`, `*.db-shm`, `*.db-wal` (the SQLite database and its temporary files; see D-17)
  - `.env*`, `appsettings.Local.json` (local secrets)
  - OS clutter (`.DS_Store`, `Thumbs.db`)
  - personal configuration folders for various editors and coding-assistant tools

**Trade-offs.** None. After pulling, other clones simply stop tracking those files.

---

### D-17 · The database file is not committed
**Status:** Done

**In plain words.** Each developer has their own `finance.db`. The *structure* of the database is shared through migrations; the *contents* are personal test data.

**Technical detail.** Binary database files can't be merged. Committing them would overwrite each other's data and could leak personal entries. A fresh database is created from the migrations with `dotnet ef database update` or automatically at startup (D-46). Demo data for presentations is generated by a seeder (D-47), not by a committed file.

---

## 4. Authentication and users

### D-20 · ASP.NET Core Identity for registration and login
**Status:** Done 2026-10-23 (registration works since D-71). Originally partly done: Identity is configured in `Program.cs`, and the Login and Register pages load. **Registering doesn't work yet:** `FullName` is required (D-22), and the default Register page has no field for it, so saving fails with `NOT NULL constraint failed: AspNetUsers.FullName`. This is resolved by scaffolding the Register page in phase 2 (D-71). *Resolved 2026-10-23:* registering works.

**In plain words.** Building a login system yourself is risky: passwords must be stored safely, accounts must be locked after repeated wrong guesses, sessions must be secure. Microsoft provides **ASP.NET Core Identity**, a tested, maintained system that does all of this. We use it rather than writing our own.

**Technical detail.**
- **Packages**
  - `Microsoft.AspNetCore.Identity.EntityFrameworkCore` (Data project) stores users, password hashes, roles, and claims in our database through EF Core.
  - `Microsoft.AspNetCore.Identity.UI` (Web project) provides ready-made Register, Login, Logout, and Manage-account pages as a Razor Class Library. They're served under `/Identity/Account/...`.
- **What Identity gives us**
  - **Password hashing** with PBKDF2 (HMAC-SHA512, 100,000 iterations by default in current versions) and a random salt per user. Passwords are never stored or logged in readable form.
  - **Account lockout** after repeated failed logins: by default 5 failed attempts lock the account for 5 minutes. *Gotcha (found 2026-10-23):* Microsoft's Login page calls `PasswordSignInAsync(..., lockoutOnFailure: false)`, so lockout never triggers out of the box. Our scaffolded Login page sets it to `true` (D-76).
  - **Authentication cookies** that are encrypted and protected against tampering by the Data Protection API.
  - A **security stamp**, which invalidates existing sessions when the password changes.
  - Password strength rules, configurable in `Program.cs` (our rules: D-75).
- **Setup in `Program.cs`**
  - `AddDefaultIdentity<ApplicationUser>(...)` + `.AddEntityFrameworkStores<AppDbContext>()`
  - `app.UseAuthentication()` before `UseAuthorization()`
  - `app.MapRazorPages()`, because the Identity UI pages are Razor Pages
- **Email confirmation.** `options.SignIn.RequireConfirmedAccount` will be `false`, since the project has no email-sending service. With it `true`, nobody could finish registering.
- **Navbar.** `Views/Shared/_LoginPartial.cshtml` holds the right-hand part of the navbar and is included in `_Layout.cshtml`. *Done 2026-10-23, earlier than planned:* Identity's built-in pages require this partial to exist, and Login/Register crash with an `InvalidOperationException` without it. Since the design pass (D-77), it shows the EN | BG switch and either "Log in / Sign up" or a user menu with the user's initials and first name (from FullName).

**Alternatives.**
- *Custom user table + hand-written hashing*: educational, but easy to get dangerously wrong.
- *External login (Google, Microsoft)*: convenient for users, but needs registered API keys. It can be added on top of Identity later.

**Trade-offs.** Identity adds about seven tables (`AspNetUsers`, `AspNetRoles`, `AspNetUserClaims`, etc.), and its pages look generic until customised. To customise a page, it can be **scaffolded**: copied into our project as editable files. We'll do this for the Register page if it needs extra fields (see D-22).

---

### D-21 · `AppDbContext` inherits from `IdentityDbContext<ApplicationUser>`
**Status:** Done 2026-10-22; in the database since the migration `20261023113140_InitialCreate` (D-45)

**In plain words.** Users and finance data live in the same database, so a transaction can point directly at the user who owns it.

**Technical detail.**
- `IdentityDbContext<TUser>` already defines the `DbSet`s and table configuration for Identity.
- Our context inherits it and adds our own sets.
- In `OnModelCreating` we **must call `base.OnModelCreating(builder)` first**. Otherwise Identity's key and index configuration is lost and migrations fail.

**Alternatives.** A separate database for users. It gives better isolation, but you can't have foreign keys between users and their data, and there's twice the configuration.

---

### D-22 · `ApplicationUser` with extra profile fields
**Status:** Done 2026-10-22; in the database since the migration `20261023113140_InitialCreate` (D-45). The property is spelled `WorkPlace` in the code.

**In plain words.** The standard user record has an email and a password. We add a full name and optional details about the person's finances (workplace, preferred bank), as described in the project brief.

**Technical detail.**
```csharp
public class ApplicationUser : IdentityUser
{
    public string FullName { get; set; } = null!;   // required, max 100
    public string? Workplace { get; set; }          // optional, max 100
    public string? PreferredBank { get; set; }      // optional, max 100
    public DateTime CreatedAt { get; set; }         // UTC
}
```
- `IdentityUser` provides `Id` (a GUID string), `UserName`, `Email`, `PasswordHash`, `SecurityStamp`, lockout fields, etc.
- FullName is collected on a scaffolded Register page (decided in D-71), so it can stay required.

**Privacy / data minimisation.** The application is used in the EU, so GDPR's principle of collecting only necessary data applies. We deliberately **do not** store IBANs, card numbers, bank login credentials, or national ID numbers. Workplace and preferred bank are optional and can be left empty.

---

## 5. Database design

### Entity overview

```
ApplicationUser 1 ──< Wallet 1 ──< Transaction >── 1 Category
       │                                                │
       └──────────────────< Category (custom) >─────────┘
                    (UserId = null → built-in)
```

---

### D-30 · `Wallet` table
**Status:** Done 2026-10-22; in the database since the migration `20261023113140_InitialCreate` (D-45). It replaces the original `Account` table (D-73). Keeping the table at all was decided in D-70.

| Field | Type | Rules |
|---|---|---|
| `Id` | int | primary key |
| `UserId` | string, FK → AspNetUsers | required; the owner |
| `Name` | string | required, max 100 |
| `Description` | string? | max 500 |
| `Type` | enum `WalletType` | Cash / Bank / Savings / Card |
| `InitialBalance` | decimal | the amount in the wallet when it was added to the app |
| `CreatedAt` | DateTime (UTC) | when the wallet was added; set by the server (added 2026-11-26, D-88) |

**In plain words.** A wallet is any place money sits: cash, a bank account, a savings account, a card. Each belongs to one user.

**Technical detail.** `WalletType` is a C# `enum`. EF stores it as an integer by default, which is compact and fast. It could be stored as text with `.HasConversion<string>()` for readability in database tools; we keep integers unless there's a need.

**Default wallet.** *(Done 2026-10-23.)* Every new user gets one wallet, "Cash" (type Cash, initial balance 0), so they can record a transaction straight away. It is created in the scaffolded Register page's `OnPostAsync` (D-71), right after `UserManager.CreateAsync` succeeds. The user can rename or delete it like any other wallet.

---

### D-31 · Current balance is calculated, not stored
**Status:** Done 2026-11-26: `Services/BalanceCalculator.CurrentBalance(wallet)`, used by the Wallets pages (D-79) and covered by unit tests (D-100). It replaced the stored `Balance` column from the initial migration.

**In plain words.** Instead of saving a "current balance" number and trying to keep it correct every time a transaction is added, edited, or deleted, we store only the **starting balance** and calculate the current balance from the transactions. Then the balance can never be wrong or out of sync: it is always the true sum.

**Technical detail.** `CurrentBalance = InitialBalance + Σ(income transactions) − Σ(expense transactions)`, computed in a query or a service method when displayed.

**Alternatives.** Store `Balance` and update it in every create/edit/delete. That's faster to read, but each of those three operations has to adjust it correctly, including when a transaction moves between wallets or changes category type. A single bug there corrupts balances permanently.

**Trade-offs.** One extra sum per page view. At personal-finance data volumes (thousands of rows) this is negligible. If it ever mattered, a cached balance could be added and verified against the calculated one.

---

### D-32 · `Category` table: built-in and custom categories in one table
**Status:** Done 2026-10-22; in the database since the migration `20261023113140_InitialCreate` (D-45). The rules enforced in controllers (built-ins read-only, friendly duplicate check) are done since 2026-11-26 (D-82); the `Icon` column was added then too.

| Field | Type | Rules |
|---|---|---|
| `Id` | int | primary key |
| `Name` | string | required, max 50 |
| `Description` | string? | max 200 |
| `Icon` | string | required, max 30; an icon name such as `apple` (added 2026-11-26, D-82) |
| `Type` | enum `TransactionType` | Income / Expense |
| `UserId` | string?, FK → AspNetUsers | `null` = built-in, visible to everyone; otherwise owned by that user |

**In plain words.** Everyone gets the same starting set of categories. Users can also create their own, which only they can see. Both kinds live in one table; the only difference is whether the category has an owner.

**Technical detail.**
- A user sees categories `WHERE UserId IS NULL OR UserId = @currentUser`.
- Built-in categories can't be edited or deleted by users (checked in the controller).
- **Unique index** on `(UserId, Name, Type)`, so one user can't create two "Food" expense categories.
  - *Subtlety:* in SQLite, as in standard SQL, `NULL` values are considered distinct in unique indexes, so the index doesn't stop duplicate *built-in* names. That's fine, because built-ins are only created by seed data (D-33), never by users.
- Even with the index, the controller also checks for duplicates against the built-in names, so a user gets a friendly validation message instead of a database error.

**Alternatives.**
- Two tables (`DefaultCategory`, `UserCategory`): transactions would need two possible foreign keys, which is messy.
- Copying the defaults to every new user: simple queries, but duplicated rows, and improving a default later doesn't reach existing users.

---

### D-33 · Built-in categories are created by seed data (`HasData`)
**Status:** Done 2026-10-22; in the database since the migration `20261023113140_InitialCreate` (D-45)

**In plain words.** The default categories are part of the database definition itself, so every new database, on any computer, has them automatically.

**Technical detail.**
- In `OnModelCreating`: `modelBuilder.Entity<Category>().HasData(new Category { Id = 1, Name = "Salary", Type = Income }, ...)`.
- EF writes these rows into a migration as `InsertData` calls.
- `HasData` requires **fixed primary key values**, because EF compares them between migrations to detect changes. The 12 built-in categories use IDs 1–12.
  - ~~So built-in IDs are reserved (1–100).~~ *Corrected 2026-10-22:* nothing reserves a range. SQLite's `AUTOINCREMENT` continues from the highest ID ever used, so the first custom category gets ID 13.
  - A category is built-in because its `UserId` is `null` (D-32), **never** because of its ID. No code may check "ID ≤ 100" or similar.
  - Adding a built-in category later is still safe: EF's `InsertData` uses an explicit ID, so a new built-in gets the next free ID at the time its migration is created.
- Seed list:
  - **Income:** Salary, Freelance, Gifts, Other income.
  - **Expense:** Food, Rent, Utilities, Transport, Health, Entertainment, Shopping, Other.

**Alternatives.** Seed at startup in code (check if empty, then insert). That's more flexible, but the data isn't part of the migrations.

---

### D-34 · `Transaction` table
**Status:** Done 2026-10-22; in the database since the migration `20261023113140_InitialCreate` (D-45). Used by the Transactions pages since 2026-11-26 (D-83).

| Field | Type | Rules |
|---|---|---|
| `Id` | int | primary key |
| `WalletId` | int, FK → Wallet | required |
| `CategoryId` | int, FK → Category | required |
| `Amount` | decimal | required, > 0, max 2 decimal places |
| `Date` | `DateOnly` | required; the day the money moved |
| `Description` | string? | max 200 |
| `CreatedAt` | DateTime (UTC) | set automatically |

**Technical notes.**
- The class is called `Transaction`. `System.Transactions.Transaction` also exists in .NET, but that namespace isn't among the implicit usings, so there's no clash. If one ever appears, the fully qualified name `PersonalFinanceManager.Data.Transaction` resolves it.
- The table will be named `Transactions` (from the `DbSet`). `TRANSACTION` is a SQL keyword, but EF always quotes identifiers, so this is safe either way.
- **Indexes** on `WalletId`, `CategoryId` (created automatically for foreign keys) and on `Date`, since almost every report filters by date range.

---

### D-35 · A transaction's type (income/expense) comes from its category
**Status:** Done 2026-11-26: the type is locked while a category is in use (`CategoriesController`, D-82), the transaction form groups categories into Income and Expense, and the list's type filter uses `t.Category.Type` (D-83).

**In plain words.** We don't ask "is this income or expense?" *and* "which category?" separately, because the answers could contradict each other (an "expense" filed under "Salary"). The category already knows whether it is income or expense, so the transaction simply inherits that.

**Technical detail.**
- `Transaction` has no `Type` column. Queries use `t.Category.Type`.
- The create/edit form groups the category dropdown into Income and Expense sections (`<optgroup>`), so it's still clear to the user.
- **Consequence:** a category's `Type` can't be changed once transactions use it, because that would silently flip them all from income to expense. The edit form disables the field in that case, and the server rejects the change.

**Alternatives.** Store `Type` on both the transaction and the category and validate that they match. That's redundant data, which can end up contradicting itself.

---

### D-36 · Amounts are always positive
**Status:** Done 2026-11-26 (`TransactionFormViewModel`, D-83). The minimum is 0.01; the list adds `+` or `−` for display.

**In plain words.** You enter "45.90" for a grocery purchase, not "−45.90". Whether it adds or subtracts is decided by the category type. This avoids confusion about signs and double negatives.

**Technical detail.** `[Range(typeof(decimal), "0.01", "1000000000")]` on the view model, plus a server-side check. Totals compute `income − expense` explicitly.

---

### D-37 · Deleting is blocked while data depends on it (`DeleteBehavior.Restrict`)
**Status:** Done. 2026-10-22: the `Restrict` and `Cascade` rules are configured in `AppDbContext`. 2026-11-26: the wallet check in `WalletsController` (D-79), the category check in `CategoriesController` (D-82), and `UserDataService.DeleteAllAsync` behind the Delete account page (D-90), tested.

**In plain words.** If you try to delete a category or wallet that still has transactions, the app refuses and explains why, instead of quietly deleting all those transactions along with it.

**Technical detail.**
- EF Core's default for a *required* foreign key is **cascade delete**: deleting the parent deletes all children.
- We override this in `OnModelCreating`: `.OnDelete(DeleteBehavior.Restrict)` on `Transaction → Category` and `Transaction → Wallet`.
- The controller checks `AnyAsync(t => t.CategoryId == id)` first and shows a friendly message. The database constraint is the safety net.
- SQLite only enforces foreign keys when `PRAGMA foreign_keys = ON`. The EF Core SQLite provider turns this on automatically for every connection it opens.
- ~~**Exception:** deleting a *user* (from Identity's "Delete personal data" page) should remove all their data. The `User → Account` and `User → Category` relations cascade, and the user's transactions are removed first.~~ *Replaced 2026-10-22 by the paragraph below.* Relying on cascades alone doesn't work here: a cascade from the user to their wallets would hit the `Restrict` rule on `Transaction → Wallet`, and the deletion would fail with a foreign-key error.
- **Deleting a user (the "Delete personal data" page).** All of the user's data is deleted **explicitly, in a fixed order, inside one database transaction**:
  1. the user's transactions,
  2. their wallets,
  3. their custom categories,
  4. the user itself (`UserManager.DeleteAsync`).

  If any step fails, nothing is deleted. This code lives in a `UserDataService.DeleteAllAsync(userId)` method, called from the scaffolded `DeletePersonalData` page.
  - *Why not make `Transaction → Wallet` cascade instead?* It would also work, but then the database no longer protects against deleting a wallet that has transactions; only the controller check would. The explicit order keeps both protections, and the code shows exactly what is deleted.
  - The `User → Wallet` and `User → Category` relations stay `Cascade` as a last safety net. They never actually fire, because the rows are already gone.
  - Covered by an automated test (D-100).

---

### D-38 · Text length limits
**Status:** Done in code 2026-10-22, using `[MaxLength(n)]` attributes on the entity properties. The style decision: attributes for simple per-property rules (lengths); `OnModelCreating` for relationships, delete rules, indexes and seed data. View models (D-51) get their own `[StringLength]` attributes for form validation.

**In plain words.** Each text field has a maximum length (for example 100 characters for a name), so the pages stay readable and nobody can paste in megabytes of text.

**Technical detail.**
- `[MaxLength(n)]` / `[StringLength(n)]` annotations, or `HasMaxLength(n)` in configuration.
- **Important:** SQLite ignores declared lengths. `TEXT` has no limit, so the database itself won't enforce them.
- The limits are therefore enforced by **model validation** in the application (D-52). On a database server like SQL Server or PostgreSQL, the same configuration would also create `nvarchar(100)` / `varchar(100)` columns.

---

### D-39 · Timestamps in UTC
**Status:** Done. `ApplicationUser.CreatedAt` is set to `DateTime.UtcNow` on the Register page (2026-10-23); `Transaction.CreatedAt` in `TransactionsController.Create` (2026-11-26, D-83).

**In plain words.** "When was this record created" is stored in universal time (UTC), so it's correct regardless of time zone or daylight-saving changes. It's converted to local time only when displayed.

**Technical detail.** `CreatedAt = DateTime.UtcNow`, set in the controller or in a `SaveChanges` override. The transaction's own `Date` is a calendar date (`DateOnly`, see D-41), so it isn't affected.

---

### D-40 · Money is stored as `decimal`
**Status:** Done (kept)

**In plain words.** Computers store ordinary fractional numbers (`double`, `float`) in binary, which can't exactly represent values like 0.10. Adding 0.10 + 0.20 gives 0.30000000000000004. For money that is unacceptable, so we use `decimal`, which stores base-10 digits exactly.

**Technical detail.**
- C# `decimal` is a 128-bit base-10 type with 28–29 significant digits.
- SQLite has no decimal type, so EF Core stores it as `TEXT` (visible in the migration: `type: "TEXT"`) to keep it exact.
- Because the values are stored as text, the SQLite provider can't translate some operations (such as ordering or aggregating decimal columns) into SQL; see D-50 for how we handle this.
- Amounts are limited to 2 decimal places in validation.

**Alternatives.** Store amounts as integer **cents** (`long`). That's exact and fully supported by SQLite math, but every display and input must convert ×100 / ÷100, which is easy to forget. We keep `decimal` for clarity, and can switch if SQLite limitations become a problem.

---

### D-41 · Transaction date as `DateOnly`
**Status:** Done 2026-11-26 (transaction form and the list's period filter, D-83)

**In plain words.** A transaction happens on a *day*. Storing a full date and time would mean dealing with midnight, time zones, and "is 23:30 yesterday or today?" — so we store just the date.

**Technical detail.**
- `DateOnly` (.NET 6+) is supported by EF Core 8+ on SQLite, stored as `TEXT` in `yyyy-MM-dd` format, which also sorts correctly as text.
- MVC model binding and the input tag helper render it as `<input type="date">`, giving the browser's native date picker.
- Date range filters use inclusive bounds: `t.Date >= from && t.Date <= to`.

---

### D-45 · Migration reset before phase 1
**Status:** Done 2026-10-23. The new migration is `20261023113140_InitialCreate`.

**In plain words.** The current single migration was made before the real design existed. Since there's no real data anywhere yet, the cleanest option is to delete it and create one new "initial" migration that matches the final design, rather than stacking fix-up migrations on top.

**Technical detail.**
- Delete `Migrations/` and any local `finance.db`.
- Run `dotnet ef migrations add InitialCreate ...`.
- This is only acceptable **before** anyone has data worth keeping. From then on, every change is a new migration.

---

### D-46 · Apply migrations automatically at startup in Development
**Status:** Done 2026-10-23

**In plain words.** When the app starts on a developer's machine, it brings the database up to date by itself. Nobody has to remember to run the update command after pulling changes.

**Technical detail.**
```csharp
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
}
```
- A scope is created because `AppDbContext` is a scoped service (D-12) and can't be resolved from the root provider.
- `Migrate()` applies any pending migrations.
- `EnsureCreated()` is deliberately **not** used: it creates tables without the migrations history table, so later migrations can't run against that database.
- This is not done in production, where schema changes should be a deliberate step.

---

### D-47 · Demo data seeder (Development only)
**Status:** Done 2026-11-26 (see "As built" below)

**In plain words.** For testing and presenting, the app can fill itself with a demo user and a few months of realistic transactions, so the reports and charts have something to show.

**Technical detail.**
- A `DemoDataSeeder` class runs after `Migrate()` in Development.
- It does nothing if the demo user already exists.
- It creates the user through `UserManager<ApplicationUser>.CreateAsync` (so the password is hashed properly), then adds wallets and transactions.
- The demo credentials are documented in the README.

**As built (2026-11-26).**
- **Demo login:** `demo@example.com` / `Demo-pass-123` (constants in `DemoDataSeeder`; `example.com` is a domain reserved for examples, so it can never be a real person's address). The user is "Maria Ivanova", the design's sample person, with a workplace and preferred bank filled in.
- **Switch:** `"DemoData": { "Enabled": true }` in `appsettings.Development.json`; `Program.cs` calls `DemoDataSeeder.SeedAsync` right after `Migrate()` when it's on. Outside Development it never runs. The automated tests turn it off (`TestAppFactory` sets `DemoData:Enabled` to false), so every test still starts with an empty database; `DemoDataTests` turns it on.
- **What it creates:** 4 wallets (Cash, Bank, Savings, Card, with starting balances), added on the 1st of the month six months ago (`Wallet.CreatedAt`, D-88); 2 own categories (Interest, Subscriptions) next to the built-ins; and about 110 transactions from that month up to today: a monthly salary, freelance invoices every other month, savings interest, a birthday gift, rent, utilities, internet, two streaming subscriptions, a transport pass, weekly groceries, lunches, cinema or concerts, shopping and pharmacy visits. Eight expense categories in a month, so the doughnut also shows its "Everything else" slice (D-85).
- **Always the same data:** amounts come from `new Random(42)`, a fixed seed, so every fresh database gets the same numbers (useful when presenting and when comparing screenshots). Transactions dated after today are skipped.
- **Only once:** if the demo user already exists, nothing happens. To start over, delete `finance.db` and start the app.
- The demo user is an ordinary user: it logs in through the normal Log in page, and other users never see its data (tested).
- **Checked:** 4 tests in `DemoDataTests`: the demo user can log in and sees a Dashboard with 4 wallets; the data spans seven months with nothing in the future and 2 own categories; seeding again adds nothing; another user sees none of it. Also a real start-up on a fresh database file, logging in with the demo login, with screenshots of the Dashboard and Reports.

---

## 6. Web layer: controllers, views, forms

### D-50 · Aggregations are done in memory after filtering
**Status:** In use since 2026-11-26 (wallet balances, D-79); reports follow the same rule

**In plain words.** To calculate report totals, we first ask the database for just the relevant transactions (this user, this period), then add them up in C#.

**Technical detail.**
- Because SQLite stores `decimal` as text (D-40), the EF Core SQLite provider can't translate some decimal operations into SQL (ordering, comparisons, and aggregates in some cases), and throws at runtime when asked to.
- To stay predictable, queries **filter in SQL** (by user, date, wallet: all integer, date, or text comparisons SQLite handles) and then **aggregate with LINQ to Objects** after `ToListAsync()`.
- A user's transactions over a period number in the hundreds or thousands, so the cost is negligible.

**Alternatives.**
- A different database with native decimal support (PostgreSQL / SQL Server): the sums would run in SQL.
- Storing cents as `long` (D-40).

---

### D-51 · View models instead of binding entities directly
**Status:** In use since 2026-11-26: `WalletFormViewModel` (D-79). A test checks that an extra `UserId` form field is ignored.

**In plain words.** Forms don't write straight into database objects. Each form has its own small class listing exactly the fields the user is allowed to submit. This stops someone from sneaking extra fields into the request, for example setting `UserId` to another person's ID.

**Technical detail.**
- This prevents **over-posting** (mass assignment). Model binding fills *every* matching property, so binding an entity directly would let a crafted request set `UserId`, `Id`, or `CreatedAt`.
- View models such as `TransactionFormViewModel` contain only `WalletId`, `CategoryId`, `Amount`, `Date`, `Description`, plus the dropdown lists.
- The controller copies the values onto the entity and sets owner fields itself from the logged-in user.
- `[Bind]` attribute whitelisting was considered, but it's easy to forget when a field is added, and it mixes validation concerns into the entity.

---

### D-52 · Validation: data annotations + `ModelState`, client and server
**Status:** In use since 2026-11-26 (wallet forms, D-79). The decimal-comma fix is still planned for phase 9.

**In plain words.** Every form is checked twice:
- in the browser, for instant feedback ("Amount is required"),
- on the server, which is the check that counts, because browser checks can be bypassed.

**Technical detail.**
- Attributes on view models: `[Required]`, `[StringLength]`, `[Range]`, `[DataType]`, `[Display(Name = ...)]`.
- Controllers check `ModelState.IsValid`. If it's invalid, they redisplay the same view with messages (`asp-validation-for`, `asp-validation-summary`).
- Client-side, `_ValidationScriptsPartial.cshtml` (jQuery Validation + Unobtrusive, already in the template) reads the same rules from `data-val-*` attributes generated by the tag helpers. One definition, two enforcement points.
- Business rules that attributes can't express are added with `ModelState.AddModelError(...)`. Examples: "this category belongs to someone else", "a category with this name already exists".
- *Done 2026-11-26 (D-91): the decimal-comma fix below is in place.*
- **Known pitfall: decimal commas in the browser check.** The server reads amounts in the current culture (D-91), so in Bulgarian it correctly accepts `45,90`. But jQuery Validation's built-in `number` and `range` rules only understand a dot. The browser would then block a valid Bulgarian amount before it ever reaches the server.
  - **Fix:** a small script, `wwwroot/js/validation-culture.js`, replaces `$.validator.methods.number` and `$.validator.methods.range`. The replacements read the decimal separator from a `data-decimal-separator` attribute that the layout sets on `<html>` from the current culture.
  - The script is loaded in `_ValidationScriptsPartial.cshtml`, after the validation libraries.
  - It's built in phase 9, together with the Bulgarian translation, and tested by hand in both languages.
  - *Alternative considered:* turn the comma into a dot before submitting and always parse with the invariant culture. That's simpler, but users would see their input change, and server-side parsing would ignore the chosen language.

---

### D-53 · Post/Redirect/Get and confirmation messages
**Status:** Done 2026-11-26. `_Layout.cshtml` shows `TempData["Message"]` as `.alert-success` (a green box with a check mark, in the design's colours; the design itself has no success message).

**In plain words.** After you save a form, the app sends you to a new page instead of showing the result directly. That way, refreshing the browser doesn't submit the form a second time and create a duplicate transaction.

**Technical detail.**
- A successful `POST` returns `RedirectToAction(nameof(Index))`.
- The success message ("Transaction saved") is passed through `TempData`, which survives exactly one redirect, and is shown by the layout as an alert box (styled with the design's CSS, D-78).

---

### D-54 · Deleting needs a confirmation page and a POST
**Status:** In use since 2026-11-26 (wallets, D-79)

**In plain words.** Clicking "Delete" first shows "Are you sure?" with the details. Only the confirm button actually deletes.

**Technical detail.**
- `GET /Transactions/Delete/5` shows the confirmation.
- `POST /Transactions/Delete/5` (action `DeleteConfirmed`, with `[HttpPost, ActionName("Delete")]`) performs it.
- A `GET` request must never change data: browsers, link previews, and crawlers follow `GET` links freely. It also lets anti-forgery protection apply (D-61).

---

### D-55 · Async database calls
**Status:** In use since 2026-11-26 (`WalletsController`)

**In plain words.** While waiting for the database, the server can serve other requests instead of standing idle.

**Technical detail.** Controller actions are `async Task<IActionResult>` and use `ToListAsync`, `FirstOrDefaultAsync`, `SaveChangesAsync`. Waiting on I/O releases the thread back to the pool.

---

### D-56 · Controllers and site structure
**Status:** In progress: `HomeController`, `WalletsController` (D-79), `CategoriesController` (D-82), `TransactionsController` (D-83) and `ReportsController` (D-85) exist, `HomeController.Index` shows the Dashboard to logged-in users (D-87), and `ProfileController` (D-89) exists (2026-11-26). All planned controllers are built.

| Controller | Actions | Notes |
|---|---|---|
| `HomeController` | `Index`, `Privacy`, `Error` | `Index` shows a landing page to visitors and the dashboard to logged-in users |
| `ProfileController` | `Index`, `Edit` | Edits `ApplicationUser` fields via `UserManager` |
| `WalletsController` | `Index`, `Create`, `Edit`, `Delete` | Index shows calculated balances (D-31) |
| `CategoriesController` | `Index`, `Create`, `Edit`, `Delete` | Built-ins are read-only |
| `TransactionsController` | `Index` (with filters), `Create`, `Edit`, `Delete` | Filters are query-string parameters, so filtered views can be bookmarked |
| `ReportsController` | `Index` | Period/wallet filters; totals, tables, charts |

Identity's pages (`/Identity/Account/Register`, `/Login`, `/Logout`, `/Manage`) come from the Identity UI package (D-20).

**Naming note.** ~~`AccountsController` (wallets) and Identity's `/Identity/Account/...` (user login) both use the word "account". They don't conflict technically, because Identity's pages live in a separate *area*. In the UI, wallets are labelled "Accounts" and login-related links say "Login" or "Profile", to keep them clearly apart.~~ *Replaced 2026-10-22:* the clash is removed by renaming the money containers to **wallets** (D-73). "Account" now only ever means the user's login, i.e. Identity's `/Identity/Account/...` pages.

---

## 7. Security

### D-60 · Every query is scoped to the logged-in user
**Status:** In use since 2026-11-26 (`WalletsController`, D-79; `CategoriesController`, D-82; `TransactionsController`, D-83), with automated ownership tests (D-100)

**In plain words.** This is the most important security rule in the app: **a user can only ever see or change their own data.** Every list, every edit, and every delete checks ownership. Typing someone else's transaction number into the address bar shows "Not found".

**Technical detail.**
- The current user's ID is read with `UserManager.GetUserId(User)`, which reads the `NameIdentifier` claim from the authentication cookie.
- Every query includes the ownership condition:
  - `Wallets.Where(w => w.UserId == userId)`
  - `Transactions.Where(t => t.Wallet.UserId == userId)`
  - Categories: `UserId == userId || UserId == null` for reading, `UserId == userId` for changing.
- Edit/Delete load the record **with** the ownership condition. A record that's missing *or* belongs to someone else both return `NotFound()` (404).
  - We return 404 rather than 403 (Forbidden) so that an attacker can't even learn that record 57 exists.
- On create/edit, the submitted `WalletId` and `CategoryId` are also checked for ownership. Without that, someone could file a transaction into another user's wallet by editing the form.
- This class of bug is called **IDOR** (Insecure Direct Object Reference). It's one of the most common web vulnerabilities, which is why this rule is applied everywhere and tested deliberately.
- **SQL injection**: not possible through EF Core LINQ queries, because values are always sent as parameters, never pasted into the SQL text.

**Alternatives.** EF Core **global query filters** (`HasQueryFilter(a => a.UserId == _currentUserId)`) apply the condition automatically to every query, so a forgotten `Where` can't leak data. It's more robust, but the logic becomes invisible when reading a controller. We start with explicit filtering for clarity, and may switch to query filters as hardening (see D-72).

---

### D-61 · Anti-forgery protection on all forms
**Status:** Done 2026-10-23 (global filter registered in `Program.cs`)

**In plain words.** Another website can't trick your logged-in browser into submitting a form to our app, for example deleting your transactions from a hidden form on a malicious page.

**Technical detail.**
- This defends against **CSRF** (Cross-Site Request Forgery).
- The `<form>` tag helper automatically adds a hidden `__RequestVerificationToken`.
- `AutoValidateAntiforgeryTokenAttribute` is registered as a **global filter** (`AddControllersWithViews(o => o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()))`). Every unsafe method (POST/PUT/DELETE) then requires a valid token, without having to remember `[ValidateAntiForgeryToken]` on each action.
- Identity's authentication cookie is `SameSite=Lax` by default, an additional layer of protection.

---

### D-62 · Login required everywhere except public pages
**Status:** Done 2026-10-23 (approach changed 2026-10-22, see D-72). `HomeController` carries `[AllowAnonymous]`.

**Note.** The fallback policy also applies to URLs that match no page. For example, `/Privacy` (the real address is `/Home/Privacy`) redirects a logged-out visitor to Login instead of showing 404. Once logged in, the same URL gives 404 (since 2026-11-26 with our own "Page not found" page, D-84). This is harmless, and it means the app doesn't reveal which addresses exist.

**Gotcha: scaffolded Identity pages.** Microsoft's built-in Identity pages are marked `[AllowAnonymous]`, but the **scaffolded copies are not**. Under the fallback policy, a scaffolded Register or Login page therefore redirects to Login, so nobody could register. Every scaffolded page that must be public needs `[AllowAnonymous]` added to its `PageModel` class. Register got it on 2026-10-23; Login, ForgotPassword and similar pages need it when they're scaffolded in phase 9 (D-74).

**In plain words.** Every page requires login unless it's explicitly marked public. A new page that someone forgets to protect is therefore protected anyway.

**Technical detail.**
- ~~`[Authorize]` on every controller except `HomeController`.~~ *Replaced 2026-10-22:* a global **fallback authorization policy** in `Program.cs`:
  ```csharp
  builder.Services.AddAuthorization(o =>
      o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
  ```
  Any endpoint without its own `[Authorize]` or `[AllowAnonymous]` attribute then requires a logged-in user.
- `[AllowAnonymous]` goes on `HomeController`, because `Index`, `Privacy` and `Error` serve visitors too.
- The Identity pages (Login, Register, ...) already carry `[AllowAnonymous]` themselves.
- ~~Static files are not affected, because `MapStaticAssets()` serves them without authorization.~~ *Corrected 2026-10-23: this was wrong.* Since .NET 9, `MapStaticAssets()` serves CSS, JS, fonts and images through **endpoints**, and the fallback policy applies to every endpoint. So logged-out visitors were redirected to Login for every file, and public pages loaded with no styling and no scripts. It went unnoticed while the pages had no styling. **Fix:** `app.MapStaticAssets().AllowAnonymous();` in `Program.cs`. Verified: `/css/site.css` returns 200 while logged out, and `/Transactions` still redirects to Login.
- Unauthenticated users are redirected to `/Identity/Account/Login?ReturnUrl=...` and sent back after logging in.

**Alternative.** `[Authorize]` on each controller: more visible, but forgetting it on one new controller exposes that page. The test in D-100 ("every non-public page redirects anonymous users to login") checks the fallback policy works.

---

### D-63 · Output encoding (XSS protection)
**Status:** In use (automatic). 2026-11-26: Razor's encoder now lets letters of all alphabets through unencoded (`UnicodeRanges.All` in `Program.cs`, D-83); HTML's special characters are still encoded, and a test checks that `<script>` in a description is shown as text.

**In plain words.** If someone types `<script>` into a transaction description, it's displayed as text, not run as code.

**Technical detail.**
- Razor HTML-encodes every `@value` by default.
- `Html.Raw` is never used on user input.
- Chart data is passed through `Json.Serialize`, which escapes it safely for embedding in a script (D-81).

---

## 8. Reports and charts

### D-80 · Reports page design
**Status:** Done 2026-11-26: the periods, the wallet filter, the totals and the per-category table with percentages (D-85); the month-by-month summary and the balance over time (D-86).

**In plain words.** You choose a period (and optionally one wallet). The page shows:
- total income, total expenses, and the difference,
- how much went to each category, and what percentage of the total that is,
- a month-by-month summary.

**Technical detail.**
- **Inputs** (query string): `period` (`thisMonth`, `lastMonth`, `thisYear`, `custom`), `from`, `to`, `walletId?`. The predefined periods are converted to `from`/`to` dates on the server.
- **Processing:** one filtered query (D-50), then LINQ `GroupBy` on category and on `(Year, Month)`.
- **Percentages:** `categoryTotal / typeTotal × 100`, rounded to 1 decimal. Division by zero is guarded: no expenses means 0%, not an error.
- **Output:** a `ReportViewModel` containing totals, a list of category rows, a list of month rows, and the chart data (D-81).

---

### D-81 · Chart.js, served locally, data embedded in the page
**Status:** Done 2026-11-26: Chart.js 4.6.1 is in `wwwroot/lib/chart.js/`; the doughnut (D-85), the grouped bars and the line (D-86) are on the Reports page, each with a table. The Dashboard's chart comes with the Dashboard. *As built:* the data goes into a `<script type="application/json">` block read by `wwwroot/js/reports.js`, rather than a `var data = …` line inside the view, and the doughnut has at most 7 slices (6 + "Everything else").

**In plain words.** Charts are drawn by Chart.js, a widely used, free charting library. Its file is stored in the project itself rather than loaded from the internet, so the app also works offline (useful for a presentation) and doesn't send visitors' data to a third party.

**Technical detail.**
- Chart.js 4 (MIT licence) is placed in `wwwroot/lib/chart.js/`, the same way the template ships Bootstrap and jQuery.
- Data goes into the page with the view model: `var data = @Json.Serialize(Model.ExpensesByCategory);`. There are no extra API endpoints or extra requests, and the data is safely escaped (D-63).
- **Chart choices:**
  - **Doughnut**: expenses by category. It shows parts of one whole, and works well up to about 8 slices; smaller categories are grouped as "Other".
  - **Grouped bar**: income vs. expenses per month. Bars are best for comparing two values side by side across periods.
  - **Line**: balance over time. Lines show a trend over continuous time.
- Every chart also has a **table with the same numbers** next to it. Charts are hard to read precisely and are inaccessible to screen readers, so the table serves both needs.
- Colours: income and expense use consistent, distinguishable colours across all charts, and are checked for colour-blind readability.

**Alternatives.**
- Google Charts: needs to load from Google.
- ApexCharts / ECharts: heavier.
- Server-rendered images: no interactivity (tooltips, toggling series).

---

## 9. Money, dates, and languages

### D-90 · Single currency: Euro (EUR)
**Status:** Planned

**In plain words.** All amounts are in euro. Bulgaria adopted the euro on 1 January 2026. Supporting several currencies would need exchange rates and conversions in every total, which is a large feature in itself.

**Technical detail.**
- Amounts are formatted with `ToString("N2")` followed by "€", **not** with the `"C"` (currency) format.
- `"C"` uses the *current culture's* currency symbol. Under `en-US` it would display "$", which would be wrong.

**Future.** Multi-currency would add a `Currency` code to `Wallet`, plus an exchange-rate source.

---

### D-91 · Languages: English first, Bulgarian added later
**Status:** Done 2026-11-26 (see "As built" at the end of this decision; it differs from the plan in a few places)

**In plain words.** The interface is written in English first. Every visible text goes through a translation system from day one, so adding Bulgarian later means filling in a translation file, not rewriting every page.

**Technical detail.**
- ASP.NET Core localization:
  - `AddLocalization(o => o.ResourcesPath = "Resources")`
  - `AddViewLocalization()`, which provides `IViewLocalizer` in views as `@Localizer["Save"]`
  - `AddDataAnnotationsLocalization()`, so validation messages and `[Display]` names are translated too
  - `app.UseRequestLocalization(...)`, with supported cultures `en` and `bg`
- **Translations** live in `.resx` resource files, e.g. `Resources/Views/Transactions/Index.bg.resx`. English is the default text itself, so no English resource files are needed.
- **Choosing the language.** A language switcher in the navbar sets the `.AspNetCore.Culture` cookie (`CookieRequestCultureProvider`). Without a cookie, the browser's `Accept-Language` header is used.
- **Numbers and dates follow the culture.** `bg-BG` shows `1 234,56` and `22.10.2026`; `en` shows `1,234.56`. The model binder also parses input using the current culture: in Bulgarian, the decimal separator is a comma.
- **Built-in category names** are translated by looking up their stored English name as a resource key. Users' own categories are shown exactly as typed.
- **Identity UI pages** are not localized out of the box. They'll need to be scaffolded to translate them (part of phase 9).
- **Decimal commas in forms.** The browser-side validation needs a culture-aware fix for Bulgarian amounts like `45,90` (see the pitfall in D-52). That fix is also part of phase 9.

**Trade-offs.** Wrapping every string in `Localizer[...]` from the start costs a little effort now, but saves going through every view later.

*Note (2026-11-26):* in practice the views were written in plain English first and wrapped in one pass at the end, in phase 9.

**As built (2026-11-26).**
- **One translation file instead of one per view:** `Resources/SharedResource.bg.resx` (about 280 texts), read through `IStringLocalizer<SharedResource>`. `SharedResource.cs` is an empty class that only names the file. Every view gets it as **`L`** (`@inject` in both `_ViewImports.cshtml`, for Views and for the Identity pages); controllers and Identity page models get it from dependency injection. One file is easier to keep complete than one per page, and many texts (Cancel, Save changes, Are you sure?) are shared.
  - **The English text is the key** (`L["Save changes"]`), so English needs no file and the code stays readable. Where one English word needs two Bulgarian words, the second use gets its own key, and a small default file `Resources/SharedResource.resx` gives its English text: so far only `Income (total)` → "Income" (bg "Приходи", a total) next to `Income` (bg "Приход", a transaction type).
  - **Texts with numbers** use placeholders: `L["Edit {0}", name]`, `L["Showing {0}–{1} of {2} transactions", …]`. Singular and plural are separate keys ("{0} wallet" / "{0} wallets" → "{0} портфейл" / "{0} портфейла"), chosen by the small helper `L.Count(n, one, many)`.
  - **Messages stored for later** (the green "Wallet created" after a redirect, Identity's "Your password has been changed.", the error page's title and text) are kept in English and translated where they're shown (`_Layout.cshtml`, `_StatusMessage.cshtml`, `StatusPage.cshtml`).
- **Validation messages:** `AddDataAnnotationsLocalization` sends `[Display(Name = …)]` and every `ErrorMessage` through the same file. For that, every rule now spells out its message (`[Required(ErrorMessage = "The {0} field is required.")]` → „Полето „Име“ е задължително.“) and every field has a display name. MVC's own messages (e.g. letters typed into an amount) are set in `Program.cs` through `ModelBindingMessageProvider`. Identity's messages (password rules, "already exists") come from `Services/LocalizedIdentityErrorDescriber`.
- **Choosing the language:** the **EN | BG** switch in the navbar is a small form that posts to `LanguageController.Set`, which stores the `.AspNetCore.Culture` cookie for a year and goes back to the same page. It only redirects within the site (`LocalRedirect`), so a forged return address can't send anyone elsewhere (tested). `UseRequestLocalization` in `Program.cs` reads the cookie, else the browser's language, else English; supported: `en`, `bg`.
- **Numbers and dates follow the language** through the request's culture: `1 234,56 €` and `21 окт 2026` in Bulgarian. Amounts are **read** in the same language, so `45,90` is accepted in Bulgarian.
  - The **Starting balance** box was changed from `type="number"` to a text box like the transaction amount (D-83), because a number box only accepts a dot.
  - **Gotcha found while testing:** `[Range(typeof(decimal), "0.01", …)]` reads its own limits ("0.01") in the *current* language, and in Bulgarian that isn't a number, so the Add transaction page crashed. Both `[Range]` attributes now have `ParseLimitsInInvariantCulture = true`.
  - The browser-side check (D-52) is done: `wwwroot/js/validation-culture.js`, loaded after the validation libraries, replaces jQuery Validation's `number` and `range` rules with versions that read the decimal separator from `<html data-decimal-separator="…">`, which the layout sets from the culture. `<html lang="…">` follows the language too (screen readers, and the charts' axis numbers via `Intl.NumberFormat`).
- **Built-in categories** are stored in English (D-33) and shown translated (`L.CategoryName(name, isBuiltIn)`: Food → „Храна“); the user's own categories, wallets and descriptions are shown exactly as typed. The flag travels with the data (`CategoryShare.IsBuiltIn`, `TransactionListItemViewModel.CategoryIsBuiltIn`); "Everything else" (D-85) counts as built-in for this.
  - **Sorting** of categories (Categories page, dropdowns) happens in C# by the name as shown, so Bulgarian lists are in Bulgarian alphabetical order.
  - **Duplicate names (D-82):** a new category also clashes with a built-in's *translated* name, so a Bulgarian user can't create a second „Храна“.
  - **Wallet types and income/expense** are shown translated (`L.Enum(value)`, `L.EnumOptions<T>()` for dropdowns, replacing `Html.GetEnumSelectList`).
- **Sign-up** names the default wallet in the language of the page: "Cash" or „В брой“ (D-30).
- **Chart texts** (legend, tooltips, accessible descriptions) come from the page; `reports.js` has no English left. The burger button's "Open/Close menu" labels come from data attributes.
- The **demo data** (D-47) stays English: it is sample content, like anything a user types.
- **Guarding completeness:** `TranslationTests.EveryTextInTheCode_HasABulgarianTranslation` scans the Web project's `.cs` and `.cshtml` files for every way a text reaches the translator (`L[…]`, `ErrorMessage`, `Display(Name …)`, `TempData["Message"]`, `StatusMessage`, `L.Count`…) and fails if any is missing from the Bulgarian file. A new English text without a translation therefore breaks the build's tests.
- **Checked:** 9 tests in `TranslationTests` (completeness; English default; the switch and its safe return address; built-in vs. own names; decimal comma in and out; translated validation messages; the default wallet's name; the translated-name duplicate check; the two meanings of "Income"), and headless Firefox screenshots of the Dashboard, Transactions, Add transaction, Categories and Reports in Bulgarian. One layout fix came from them: the transaction list's actions column was widened for „Редактирай · Изтрий“.

---

## 10. Scope

### D-95 · Deliberately out of scope (for now)
**Status:** Decided

| Feature | Why not now | How it would fit later |
|---|---|---|
| Budgets per category with over-budget warnings | Not in the core requirements | New `Budget` table (UserId, CategoryId, Limit, From, To); spending calculated like reports |
| Scheduled / recurring payments, "upcoming payments" | Not in the core requirements | New `ScheduledPayment` table; "Mark as paid" creates a transaction |
| Transfers between own wallets | Would distort income/expense statistics unless modelled specially | A `Transfer` record, or two linked transactions excluded from reports |
| Multiple currencies | Needs exchange rates everywhere | `Currency` on `Wallet` + a rate service |
| Bank synchronisation | Needs bank APIs and a PSD2-licensed aggregator | An import service creating transactions |
| Tax estimates for utilities and rent | Rules vary and change; needs a reliable source | A report on top of existing categories |
| Email notifications | Needs an email-sending service | `IEmailSender` implementation |

---

## 11. Testing

### D-100 · Automated tests in a separate `PersonalFinanceManager.Tests` project
**Status:** Done 2026-11-26 (project created with phase 3; every later phase adds its tests). 159 tests: 3 balance unit tests, 17 for the Wallets pages, 26 for the Categories pages, 28 for the Transactions pages, 7 for the home page and Dashboard, 6 for the error page, 7 for the Profile page, 12 for the account pages, 4 for the demo data, 10 for the translation, and for reports 17 calculator, 9 period and 14 page tests.

**In plain words.** Some mistakes can't be seen by clicking around as one user. The most dangerous one is a page that shows another user's data. Automated tests are small programs that use the application the way a person would and check the result. They can be re-run in seconds after every change, so a bug that was fixed once stays fixed.

**Technical detail.**
- **Project.** `PersonalFinanceManager.Tests`, an xUnit test project referencing both `Data` and `Web`. It's added to the solution and run with `dotnet test`.
- **Packages** (pinned like D-07):
  - `xunit` 2.9.3 and `xunit.runner.visualstudio` 3.1.4
  - `Microsoft.NET.Test.Sdk` 17.14.1
  - `Microsoft.AspNetCore.Mvc.Testing` 10.0.12 (same version as the other ASP.NET Core packages), which provides `WebApplicationFactory`
  - The `dotnet new xunit` template also adds `coverlet.collector` (code-coverage measurement); it was removed, since coverage isn't measured.
- **How the app is started in tests.**
  - `WebApplicationFactory<Program>` starts the real web app in memory, with the real middleware, controllers, Identity and anti-forgery. Tests send it HTTP requests through an `HttpClient`.
  - ~~`Program` must be visible to the test project. This needs one line at the end of `Program.cs`: `public partial class Program { }`.~~ *Corrected 2026-11-26:* not needed on .NET 10. ASP.NET Core 10 makes the top-level `Program` class public itself, so `Program.cs` is unchanged.
  - The database is replaced by a **SQLite in-memory database** that is kept open for the duration of each test. That's the same database engine as production, so the decimal and foreign-key behaviour (D-40, D-37) is identical. It's just never written to disk, and every test starts clean.
- **As built (2026-11-26).**
  - `TestAppFactory` (a `WebApplicationFactory<Program>`) opens one `SqliteConnection("DataSource=:memory:")`, swaps it in for `finance.db`, and runs in the `Development` environment, so `Program.cs` applies the migrations to the empty database (D-46). Built-in categories exist as usual.
  - **Gotcha: swapping the database.** Removing only `DbContextOptions<AppDbContext>` isn't enough on EF Core 9+: `AddDbContext` also registers an `IDbContextOptionsConfiguration<AppDbContext>` that would still add the `finance.db` connection. Both are removed before the new `AddDbContext`.
  - xUnit creates a new test-class instance for every test, and `WalletsTests` creates a new factory in its constructor, so **every test gets its own app and its own empty database**. Starting the app takes a fraction of a second, so the whole suite runs in about 5 seconds.
  - `TestClients` acts like a browser: `RegisterAsync` signs up through the real Sign up page (the client then holds the login cookie), and `PostFormAsync` first opens a page to read its anti-forgery token (D-61), then posts the form with it. Clients don't follow redirects, so tests can check *where* a request redirects to.
  - Data the pages can't create yet (transactions, until phase 5) is added directly through `TestAppFactory.WithDb(...)`, which is also how tests check what a request changed.
  - **The ownership tests were checked to work:** with the `UserId` condition temporarily removed from `FindOwnWalletAsync`, the "user B" tests failed as expected, then passed again with it restored.
- **Reports (phase 6) tests:** calculator: totals, grouping and order, percentages and rounding, no expenses → 0 %, no transactions, ≤ 7 slices kept, more joined into "Everything else"; periods: this month (default), last month (also across New Year), February in a leap year, this year, custom, reversed custom dates, custom without dates, unknown period; page: login required, totals and table for a custom period (excluding other months), no expenses → message and no chart script, wallet filter, another user's transactions never counted (also via their wallet ID), a `</script>` category name stays escaped in the chart data, and the period buttons keep the chosen wallet.
- **Transactions (phase 5) tests:** anonymous visitors are sent to Log in (4 URLs); a new user sees the empty state; Create saves (with a server-set `CreatedAt`) and the list shows it with date and signed amount; a transaction changes the wallet's balance; `?walletId=` preselects the wallet; bad amounts are refused (0, negative, empty, 3 decimals); a category is required; with no wallets the form asks for one; a description is shown as text, not run as code, with non-Latin letters intact; Edit changes every field incl. the wallet and shows the amount with 2 decimals; Delete removes it and unblocks deleting the wallet; each filter (wallet, type, period, category) and an empty result; newest-first order and 20 per page; and user B: doesn't see A's transactions (also not by filtering on A's wallet), gets 404 on A's Edit/Delete pages and POSTs, can't add into A's wallet, can't use A's category, and can't move their own transaction into A's wallet.
- **Categories (phase 4) tests:** anonymous visitors are sent to Log in (4 URLs); the list shows the built-ins with their icons; Create saves an own category; `?type=Income` preselects Income; a name that exists for the type is refused (exact, different case, surrounding spaces); the same name with the other type is allowed; an icon outside the list is refused; built-ins give 404 on Edit/Delete pages and hand-made POSTs; Edit changes name, type and icon when unused; Edit refuses a type change but still renames while transactions use it; Delete removes an unused category and is refused while in use; and user B: doesn't see A's category, may reuse its name, gets 404 on its pages, can't edit or delete it, and can't create one in A's name.
- **Wallets (phase 3) tests:** anonymous visitors are sent to Log in (4 URLs); a new user has the Cash wallet; Create saves and redirects; Create without a name shows the form again and saves nothing; Edit changes the wallet; Delete removes an empty wallet; Delete is refused while transactions exist; the list's balance counts income and expenses; and user B: doesn't see A's wallet in the list, gets 404 on A's Edit and Delete pages, can't edit or delete it with a hand-made POST, and can't create a wallet in A's name by adding a `UserId` field.
- **What is tested (minimum set).**

| Area | Test |
|---|---|
| Ownership (D-60) | For each controller: user A creates a record; user B gets **404** on its Details/Edit/Delete, and A's record isn't in B's lists. Also: B can't submit a transaction into A's wallet or category. |
| Login required (D-62) | Every non-public URL redirects an anonymous visitor to the login page. |
| Balance (D-31) | Initial balance + income − expenses gives the expected figure, including after an edit and a delete. |
| Category rules (D-35, D-37) | A built-in category can't be edited or deleted. A used category can't be deleted or have its type changed. |
| User deletion (D-37) | Deleting a user removes all their data and leaves other users' data untouched. |
| Reports (D-80) | Totals, per-category percentages (including the "no expenses → 0%" case), and monthly grouping over a known data set. |

- **Plain unit tests**, without the web host, are used for pure calculations (balance, report building). For these, the calculation lives in a class that doesn't depend on controllers.

**Alternatives.**
- *Manual testing only:* no setup, but ownership bugs are easy to miss and come back unnoticed.
- *EF Core's InMemory provider* instead of SQLite in-memory: faster to set up, but it doesn't enforce foreign keys and doesn't behave like SQLite with decimals, so tests could pass while the real app fails.
- *NUnit / MSTest:* equivalent; xUnit is the default in the .NET templates and in ASP.NET Core's own documentation.

**Trade-offs.** Writing tests takes time in every phase. The ownership tests are the ones that justify it, since they guard the app's most important rule.

---

## 12. Later decisions (D-70 onwards)

This section started as the list of **open** decisions (D-70 – D-72); all three were resolved on 2026-10-22 and are kept here with their reasoning. Decisions made later during development (D-73 onwards) are added here too, in the order they were made.

### D-70 · Keep separate accounts (wallets), or attach transactions directly to the user?
**Status:** Decided 2026-10-22: **keep accounts** (Option A). A default "Cash" wallet is created at registration (D-30).

*Note:* this decision was written before the rename to **wallets** (D-73), so it still says "accounts". Read every "account" below as "wallet".

**The question.** The core requirements don't mention multiple accounts. Do we keep the `Account` table?

**Option A: keep accounts.** User → Account → Transaction.
- ✅ Matches the original project brief, which describes a balance page per wallet/bank account and comparisons between them.
- ✅ Gives a meaningful "current balance" per account and in total (D-31).
- ✅ The `Account` table already exists.
- ✅ Adding it *later* would be costly: a migration that adds a required `AccountId` to every existing transaction (which account would old transactions go to?), plus changes to every form, filter, and report.
- ❌ One more page (Accounts) and one more dropdown on the transaction form.
- ❌ Users must create an account before their first transaction. *Mitigation:* create a default "Cash" account automatically at registration.

**Option B: no accounts.** User → Transaction.
- ✅ Simplest possible model, one less page.
- ❌ No per-wallet balances. "Total balance" becomes just "income minus expenses since you started", with no starting amount unless one is added to the profile.
- ❌ The original brief's account-balance page can't be built without reworking the data model later.

**Recommendation.** Option A. The extra work now is small, and adding accounts later would be much more expensive.

---

### D-71 · Where FullName is entered
**Status:** Decided 2026-10-22: **scaffold the Register page**

*Done 2026-10-23.* The Register page is scaffolded into `Areas/Identity/Pages/Account/` and uses `ApplicationUser`. Our changes to Microsoft's copy:
- `InputModel.FullName` with `[Required]`, `[StringLength(100)]` and `[Display(Name = "Full name")]`, plus a matching input box in `Register.cshtml`.
- In `OnPostAsync`: `user.FullName` and `user.CreatedAt` (UTC) are set before `CreateAsync`, and the default "Cash" wallet is created once the user exists (D-30).
- `AppDbContext` injected into the page's constructor, to save the wallet.
- `[AllowAnonymous]` on `RegisterModel` (see the gotcha in D-62).

- **Scaffold the Register page** (chosen). FullName is collected at sign-up, so the user is complete immediately. This needs the Identity scaffolder (`dotnet aspnet-codegenerator identity`, now in the tool manifest, D-15), and the Register page will need scaffolding anyway for Bulgarian translation (D-91). The scaffolded page is also where the default "Cash" wallet is created (D-30).
- **Collect it on the Profile page after registration.** No scaffolding, but FullName must then be nullable or have a placeholder value until it's filled in.

---

### D-72 · Hardening: global query filters and a fallback authorization policy
**Status:** Partly decided 2026-10-22:
- **Fallback authorization policy: adopted from the start** (D-62).
- **Global query filters: still open**, to be decided after the core features work.

Switching to automatic per-user filtering (D-60) and "login required by default" (D-62) makes forgetting a check impossible. The cost is that the rules become less visible when reading the code.
- **Fallback policy:** it's a few lines in `Program.cs` and affects nothing else, so there's no reason to wait.
- **Query filters:** they change how every query behaves, including in the user deletion code (D-37) and in admin-style queries. That decision is easier to make once the controllers exist and their patterns are clear. Meanwhile, the ownership tests (D-100) catch a forgotten `Where`.

---

### D-73 · "Accounts" (money containers) are renamed to "Wallets"
**Status:** Done. Decided 2026-10-22 and applied to the documentation the same day; applied to the code on 2026-10-22/23 (`Wallet.cs`, `WalletType.cs`, `Transaction.WalletId`), and in the database since the migration reset (D-45). `WalletsController` and `/Wallets` exist since 2026-11-26 (D-79).

**In plain words.** The places where a user keeps money (cash, bank account, savings, card) are called **wallets**, not "accounts". The word "account" is already used for the user's login: Identity's Register, Login and "Manage account" pages. With both meanings, it was unclear whether "account" meant *who you are* or *where your money is*. Now each word has one meaning:
- **user** (or "login account"): the person, stored in `AspNetUsers`
- **wallet**: a place where that person's money sits, stored in `Wallets`

**Technical detail.** What changes:

| Before | After |
|---|---|
| entity `Account` | `Wallet` |
| enum `AccountType` | `WalletType` (values unchanged: Cash / Bank / Savings / Card) |
| `DbSet<Account> Account` / table `Account` | `DbSet<Wallet> Wallets` / table `Wallets` |
| `Transaction.AccountId`, navigation `Transaction.Account` | `Transaction.WalletId`, `Transaction.Wallet` |
| `AccountsController`, `/Accounts`, `Views/Accounts/` | `WalletsController`, `/Wallets`, `Views/Wallets/` |
| report filter `accountId` | `walletId` |
| UI label "Accounts" | "Wallets" |

- The existing code (`Account.cs`, the `Account` table in the `InitialCreate` migration) is renamed in phase 1. No separate rename migration is needed: the old migration is deleted anyway and a fresh `InitialCreate` is generated (D-45).
- Identity's own names are **not** changed: `/Identity/Account/...` URLs, `RequireConfirmedAccount`, "account lockout". These are part of the Identity library and refer to the user's login, which matches the new meaning of "account".
- **Bulgarian UI label** (phase 9): "Портфейли" (wallets). "Сметки" (accounts, in the banking sense) is the alternative if it reads better to Bulgarian users. Only the `.resx` translation changes; the code name stays `Wallet`.

**Alternatives.**
- *Keep "Accounts"* and separate the meanings through UI labels only (the previous approach, D-56). That works technically, but the two meanings would still sit side by side in the code (`AccountsController` next to `/Identity/Account/...`) and in conversations about the app.
- *"Sources", "Pockets", "Funds"*: less common in finance apps. "Wallet" is the term used by apps like Wallet by BudgetBakers and Spendee.

**Trade-offs.** To some people, "wallet" sounds like cash only. The `Type` field (Cash / Bank / Savings / Card) and the README description make clear that a bank account or a card is also a wallet.

---

### D-74 · Identity pages: Microsoft's default design now, custom design later
**Status:** Decided 2026-10-23. *Update the same day:* Register and Login are scaffolded and already have the custom design: structure in D-77, CSS in D-78. That part of the plan happened early, in phase 2 instead of phase 9. The remaining Identity pages (Manage account, Logout confirmation, Lockout…) still use Microsoft's default design. *Done 2026-11-26 (D-90):* the remaining account pages a user can reach (Manage: password, email, personal data; Log out; Locked out; No access) are scaffolded and in the site's design.

**In plain words.** For now, the login-related pages (Register, Login, Manage account, ...) are the plain pages that come with Identity. Later they will be replaced, page by page, with our own design. The login *logic* (password checks, lockout, cookies) stays Microsoft's; only the look changes.

**Technical detail.**
- **Now:** the pages come from the `Microsoft.AspNetCore.Identity.UI` package (D-20). They use Identity's own layout plus our `_LoginPartial.cshtml` for the navbar links.
- **Exception, Register:** the Register page is scaffolded in phase 2 anyway, because it must ask for `FullName` (D-22, D-71). Registering doesn't work until then (see D-20). It keeps the default look until the redesign.
- **Later (redesign):** each page is **scaffolded**: copied into `Areas/Identity/Pages/Account/` as editable `.cshtml` + `.cshtml.cs` files with `dotnet aspnet-codegenerator identity --files "Account.Login;Account.Register;..."` (D-15). Then only the `.cshtml` markup and styles are changed.
  - A scaffolded page automatically takes priority over the package's built-in version.
  - Pages that are never scaffolded keep the default look.
  - Adding an `Areas/Identity/Pages/_ViewStart.cshtml` that points at our `_Layout.cshtml` gives all Identity pages (scaffolded or not) our navbar and styles in one step. That's a good first move of the redesign.
- **Timing:** together with the Bulgarian translation in phase 9, since the Identity pages must be scaffolded to be translated anyway (D-91). Each page is then edited once, for both design and translation.

**Alternatives.**
- *Writing our own login controllers* with `SignInManager` and `UserManager`: full control, but we'd re-implement lockout handling, return URLs, two-factor and error messages. That's more code and more room for security mistakes, for no visible benefit, because scaffolding already gives full control over the HTML.
- *Scaffolding every page now:* about 30 files to maintain before the design exists.

**Trade-offs.** Until the redesign, the Identity pages look different from the rest of the app.

---

### D-75 · Password rules: at least 8 characters, plus Identity's character rules
**Status:** Done 2026-10-23

**In plain words.** A password must be at least 8 characters long and contain an uppercase letter, a lowercase letter, a digit and a symbol. The Sign up page says so under the password field.

**Technical detail.**
- `Program.cs`: `o.Password.RequiredLength = 8` inside `AddDefaultIdentity(...)`. Identity's other defaults stay on: `RequireUppercase`, `RequireLowercase`, `RequireDigit` and `RequireNonAlphanumeric` are all `true`.
- The Register page's `InputModel.Password` has `[StringLength(100, MinimumLength = 8)]`, so the browser and the form check the length before Identity does. Both must stay in sync.
- Help text in `Register.cshtml`: "At least 8 characters, with an uppercase letter, a lowercase letter, a digit and a symbol."
- Example: `harvest-moon-42` is rejected ("Passwords must have at least one uppercase"); `Harvest-moon-42` is accepted.

**Alternatives.**
- *Minimum 8 characters and nothing else:* what the design's help text said ("At least 8 characters"). This is what current NIST guidance (SP 800-63B) recommends, since length matters more than symbol rules.
- *Identity's defaults:* 6 characters plus the four character rules.

**Trade-offs.** The character rules make passwords slightly harder to remember. The design's help text was extended to describe them.

---

### D-76 · Login page: email, password and "Remember me"
**Status:** Done 2026-10-23

**In plain words.** The Log in page asks only for email and password, plus a "Remember me" checkbox that keeps you logged in after the browser is closed. Wrong passwords count towards a temporary lockout.

**Technical detail.**
- The page is scaffolded (`Areas/Identity/Pages/Account/Login.cshtml` + `.cshtml.cs`) and uses `ApplicationUser`. It carries `[AllowAnonymous]` (D-62).
- **Removed** from Microsoft's version: "Forgot your password?", "Resend email confirmation", and "Use another service to log in". The first two need an email-sending service the project doesn't have (D-95), and no external login providers are configured. The pages themselves still exist inside the Identity package, just not linked.
- **Remember me** (`Input.RememberMe`) is passed to `PasswordSignInAsync` as `isPersistent`. When it's ticked, the login cookie survives closing the browser (14 days by default); otherwise it is a session cookie.
- **Lockout:** `lockoutOnFailure: true` (Microsoft's template has `false`, see D-20).
- **Error message** for a wrong email or password: "That email and password don't match. Please try again." (design wording). It deliberately doesn't say *which* of the two is wrong, so the page can't be used to find out which emails are registered.

**Alternatives.** Exactly what the design shows, without "Remember me". Not chosen: the checkbox is a common convenience and costs nothing.

---

### D-77 · Design pass 1: barebone Home, Log in, Sign up and navbar
**Status:** Done 2026-10-23. *Superseded the same day by D-78:* the pages now carry the design's CSS, and their class names were changed to the design's own. The structure described here still applies.

**In plain words.** The design file (`Personal Finance Manager.html`, 16 boards) was used to build the *structure* of the home page, the Log in and Sign up pages, and the navbar: the same sections, texts, fields, buttons and links. They deliberately have **no styling yet**. Colours, fonts, icons and layout come later, when the design's CSS is applied.

**Technical detail.**
- **Source.** The design file is a self-unpacking bundle: each board is a compressed HTML page inside the file. Boards used: *Landing*, *Log in and Register*, and the *Navbar* component.
- **Barebone rules.**
  - Plain HTML with descriptive class names (`hero`, `features`, `card`, `auth-card`, `field`, `site-header`, `main-links`, `manage-menu`, `user-menu`, `cta cta-primary`…) so CSS can be attached later without touching the HTML.
  - No Bootstrap classes on these pages. The design's own class `btn btn-primary` was renamed `cta cta-primary` because Bootstrap (still loaded for the rest of the site) would otherwise style it.
- **Home (`Views/Home/Index.cshtml`).**
  - A hero section and six feature cards. The card data is a small list at the top of the view.
  - Icons are placeholders (`<span class="icon" data-icon="receipt">`), to be filled when styling.
  - Wording follows D-73: the design's "Multiple accounts" / "an account" became "Multiple wallets" / "a wallet".
- **Log in / Sign up.**
  - The design shows both forms on one page; the app keeps two pages (`/Identity/Account/Login` and `/Identity/Account/Register`), each with its half and a link to the other.
  - Login was scaffolded now instead of in phase 9 (D-74).
  - Sign up texts: "Start for free in a minute", "Create account".
  - The design's validation messages are used.
- **Navbar (`_Layout.cshtml` + `_LoginPartial.cshtml`).**
  - Logo / home link.
  - **When logged in:** Dashboard, Transactions and Reports links, and a "Manage" menu (Wallets, Categories, Profile; quick actions Add transaction, New wallet, New category; three quick tips).
  - EN | BG switch.
  - **When logged out:** Log in and Sign up. **When logged in:** a user menu with initials, first name, Profile and Log out.
  - **Menus** use HTML's `<details>`/`<summary>`, which open and close without JavaScript.
  - **Current page** is marked with `aria-current="page"`.
  - **Dashboard** links to `/` (the home page becomes the dashboard for logged-in users, D-56).
- **Footer:** "Personal Finance Manager · EN | BG", from the Landing board. It replaces the template footer.

**Known gaps** (intentional for now):
- Links to pages that don't exist yet (Transactions, Reports, Wallets, Categories, Profile, the quick actions) give 404 until those phases are built.
- The **EN | BG** switch is only markup. It is wired up with the Bulgarian translation (phase 9, D-91).
- The main links are shown **only to logged-in users**; the design's Navbar board shows them always. Logged-out visitors would only be sent to the login page.
- **Privacy page:** it is no longer linked from the layout, because the design's footer has no link. It still exists at `/Home/Privacy`.
- ~~**Category icons:** the design says custom categories have "an icon you like", but `Category` has no icon field. To be decided in phase 4 (Categories).~~ *Decided 2026-11-26:* an `Icon` column with a name from the design's fixed set of 23 icons (D-82).
- **Logged-in home page:** the home page still shows the landing content to logged-in users until the Dashboard exists (phase 8). *Improved 2026-11-26:* logged-in users no longer see **Sign up** / **Log in** in the hero; they get **Add transaction** and **Transactions** instead (`SignInManager.IsSignedIn(User)` in `Views/Home/Index.cshtml`). Covered by `HomeTests`. *Done 2026-11-26:* logged-in users now get the Dashboard at `/` (D-87), and the temporary buttons were removed again.
- **The other 13 boards** (Dashboard, Transactions, Add/Delete transaction, Categories, Accounts, Profile, Reports, the Manage mega-menu, Design system, mobile view) are used when their pages are built.

---

### D-78 · Design pass 2: the design's CSS, self-hosted font and icons; Bootstrap removed
**Status:** Done 2026-10-23

**In plain words.** The home page, Log in, Sign up and the navbar now look like the design: the same colours, font, spacing, cards, buttons, icons and menus. Bootstrap, the ready-made style kit from the project template, has been removed from the layout, because the design replaces it and the two clashed.

**Technical detail.**
- **Stylesheet:** `wwwroot/css/site.css`, which replaces the template's file.
  - **The design's shared rules,** copied unchanged: `.card`, `.lift`, `.eyebrow`, `.btn`, `.btn-primary`, `.btn-ghost`, `.label`, `.input`, `.help`, `.msg-err`, `.pfm-*` for the navbar.
  - **The design's inline styles** (`style="..."` on single elements) turned into named classes: `.hero`, `.features-panel`, `.feature`, `.auth-page`, `.auth-card`, `.site-header-inner`, `.mega`, `.user-panel`… Same values, but the HTML stays clean.
  - **Class names follow the design.** The temporary `cta` names from D-77 went back to `btn`, since Bootstrap no longer competes for them.
  - **ASP.NET's validation markup** is styled to match the design:
    - `.input-validation-error` looks like the design's `.is-err` (red border, pink background);
    - `.field-validation-error` gets the `.msg-err` look with the red "!" icon;
    - the validation summary becomes the red alert box (`.alert-error`), hidden while there are no errors.
- **Font:** Inter (the design's font), **self-hosted** in `wwwroot/fonts/`:
  - `inter-latin.woff2` (48 KB) and `inter-cyrillic.woff2` (19 KB, needed for the Bulgarian UI). Both are variable fonts covering weights 400–800, taken from the design file.
  - The licence (SIL Open Font License) is in `wwwroot/fonts/Inter-OFL.txt`; the OFL requires shipping it with the font.
  - Self-hosting instead of Google Fonts follows the same reasoning as D-81: the app works offline, and visitors' browsers don't contact Google.
- **Icons:** the six feature icons are separate SVG files in `wwwroot/images/icons/`, shown with `<img>`. The logo and the small UI icons (chevrons, plus, close, burger) are inline SVG in the markup.
- **Navbar behaviour:**
  - Menus are `<details>`, so they work without JavaScript.
  - `wwwroot/js/site.js` adds: the burger button for screens under 980 px (shows the links and login area stacked), the ✕ button in the Manage menu, and closing menus on Escape or an outside click.
- **Bootstrap removed from `_Layout.cshtml`** (CSS and JS). jQuery stays, because form validation needs it.
  - The Bootstrap files remain in `wwwroot/lib/bootstrap/`, so restoring it is one `<link>` line.
  - The template's `_Layout.cshtml.css` (scoped styles for Bootstrap's navbar) was emptied.
- **Pages without their own design yet** (Privacy, Error, Identity's built-in Manage pages) get a centred column: `main:not(:has(> .hero, > .auth-page))`.
  - A few fallbacks keep Identity's Bootstrap-style markup usable: `.form-control`, `.text-danger`, `.mb-3`. Identity's `btn btn-primary` buttons automatically get the design's button style.
  - These pages are plain but functional until they are redesigned.
- **Static files must be public:** `MapStaticAssets().AllowAnonymous()`. This bug surfaced while adding the CSS (see the correction in D-62).
- **Checked visually** with headless Firefox screenshots, at 1280 px and 390 px, against the design's own Landing and Log in/Register boards: home, Log in, Sign up, error states, the open Manage and user menus, and the mobile home page.

**Alternatives.**
- *Keep Bootstrap and override it:* every design rule would fight Bootstrap's defaults (`.card` and `.btn` exist in both), with more CSS and more surprises.
- *Load Inter from Google Fonts:* simpler, but it needs internet and sends visitor data to Google.

**Trade-offs.**
- Identity's built-in pages (Manage account etc.) lose Bootstrap's look until they're redesigned (D-74).
- `:has()` requires a current browser (all major browsers since 2023).

---

### D-79 · Wallets pages (phase 3)
**Status:** Done 2026-11-26

**In plain words.** The Wallets section lets a user see all their wallets with their current balances and a grand total, add a new wallet, change one, and delete one. It looks like the design's *Accounts* board. A wallet that still has transactions can't be deleted; the page explains why instead.

**Technical detail.**
- **Controller:** `WalletsController` with `Index`, `Create` (GET + POST), `Edit` (GET + POST) and `Delete` (GET shows the confirmation, POST `DeleteConfirmed` deletes) (D-54, D-56).
  - **Ownership (D-60).** Every action reads the user ID from the login cookie (`userManager.GetUserId(User)`) and only ever loads wallets with `w.UserId == userId`. Edit and Delete use the private helper `FindOwnWalletAsync(id)`, which returns `null` for a wallet that doesn't exist *and* for one that belongs to someone else; both give `NotFound()` (404).
  - **Ownership is checked before validation** in the Edit POST, so another user's wallet is "not found" even when the submitted form is invalid.
  - **Explicit filtering** (D-60), not global query filters. D-72's query-filter question stays open; the ownership tests below now guard against a forgotten `Where`.
- **View models (D-51).**
  - `WalletFormViewModel`: the fields the New and Edit forms may send (Name, Type, Starting balance, Description). It has **no `Id` and no `UserId`**: the ID comes from the URL (`/Wallets/Edit/5`) and the owner from the login cookie, so a form can't change either.
  - `WalletListItemViewModel`: one wallet as displayed: Id, Name, Type, the calculated Balance and the number of transactions. Used by the list and the Delete page.
- **Balance (D-31):** `Services/BalanceCalculator.CurrentBalance(wallet)` = starting balance + income − expenses, with income/expense taken from each transaction's category (D-35). The query loads the wallets with `.Include(w => w.Transactions).ThenInclude(t => t.Category)` and the sums are done in C# (D-50). The total panel adds up the wallets' balances.
- **Starting balance may be negative** (`[Range(-1 000 000 000, 1 000 000 000)]`), e.g. a credit card that starts in debt. Transaction amounts stay positive (D-36); only the starting point can be below zero.
- **Delete is blocked while transactions exist (D-37).**
  - The GET page shows "This wallet can't be deleted yet. It still has N transactions…" and no delete button.
  - The POST checks again with `AnyAsync(t => t.WalletId == id)` (the page could be stale or the request hand-made) and redirects back to the Delete page instead of deleting. The database's `Restrict` rule is the last safety net.
  - Deleting the **last** wallet is allowed (D-30: the default Cash wallet is "like any other wallet"). Transactions will then need a new wallet first; phase 5 handles the empty case on the transaction form.
- **Shared form:** `Views/Wallets/_WalletForm.cshtml` holds the four fields; `Create.cshtml` and `Edit.cshtml` add their own heading and buttons. One place to change a field.
- **Confirmation messages (D-53):** after Create, Edit and Delete, `TempData["Message"]` ("Wallet created" / "Wallet saved" / "Wallet deleted") is shown once by `_Layout.cshtml`, above the page.
- **Design (the *Accounts* and *Delete transaction* boards, plus the *Icon* component):**
  - Page title row (`.page-head`), dark-green total panel with the wallet count, and a card grid (`.wallet-card`) ending in a dashed "New wallet" tile (`.newtile`).
  - Each card: the wallet-type icon, name, type badge, current balance, and **Edit** / **Transactions** links. **Transactions** links to `/Transactions?walletId=…` (a 404 until phase 5; since 2026-11-26 it opens the list filtered to that wallet, D-83).
  - Icons: `cash.svg`, `bank.svg`, `piggy.svg` (Savings) and `card.svg` in `wwwroot/images/icons/`, taken from the design's Icon component. `Models/WalletIcons.For(type)` picks the file, so the list and the Delete page share one mapping.
  - The Delete page copies the *Delete transaction* board ("Are you sure?", the item in a green box, red **Delete** and **Keep it**). Its classes (`.confirm-*`) are generic, so Categories and Transactions reuse them.
  - **Not in the design, added in its style:** the New/Edit form card (`.form-card`; the design has no board for the wallet form), the green success alert (`.alert-success`), and a quieter red-outline **Delete wallet** button on the Edit page (`.btn-danger-ghost`). The design's cards have no delete action, so Delete lives on the Edit page.
  - **Type labels:** the badges show the enum names (Cash, Bank, Savings, Card). The design's sample data says "Current account", "Savings account", "Debit card"; those are example wording, and translated labels come with the Bulgarian UI (phase 9, D-91).
  - The navbar's **Manage** item is highlighted on the Wallets, Categories and Profile pages (`.manage-menu.is-active`), matching the design's Nav with `active="manage"`.
- **Checked:** 20 automated tests (D-100), and visually with headless Firefox screenshots of the list, the form with an error, Edit, Delete, and the list at 390 px.

**Alternatives.**
- *Binding the `Wallet` entity directly in the forms:* rejected by D-51 (over-posting of `UserId`). A test now proves an extra `UserId` field is ignored.
- *A delete button on each card:* one click away from losing a wallet, and not in the design.
- *Blocking deletion of the last wallet:* not needed; an empty wallet list is a valid state.

**Trade-offs.**
- The list loads every transaction of every wallet to calculate balances. For personal data volumes this is fast (D-31, D-50).
- The Starting balance box shows the stored value as-is (e.g. `3860.5`, not `3860.50`), because a number input must use a dot and fixed formatting would follow the page's culture. Revisit with the decimal-comma fix in phase 9 (D-52).

---

### D-82 · Categories pages and category icons (phase 4)
**Status:** Done 2026-11-26. Migration `AddCategoryIcon`.

**In plain words.** The Categories page shows the income and expense categories in two sections, each with an icon. The 12 built-in ones are marked "Built-in" and can't be changed. Users can add their own: a name, income or expense, an icon picked from the design's set, and an optional description. Their own categories can be edited and deleted, with two protections: a category that transactions use can't be deleted, and it can't switch between income and expense.

**Technical detail.**
- **Database: a new `Icon` column** on `Categories` (text, max 30, required). It stores an icon *name* such as `apple`; the picture is the file `wwwroot/images/icons/apple.svg`.
  - Migration `AddCategoryIcon`: `AddColumn` plus 12 `UpdateData` calls that give the built-ins their icons (seed data, D-33). The column's default was edited by hand from `""` to `"tag"`, so any category that already exists gets a valid icon.
  - Built-in icons, from the design's Categories board: Salary briefcase, Freelance laptop, Gifts gift, Other income coins, Food apple, Rent house, Utilities bolt, Transport bus, Health heart, Entertainment ticket, Shopping bag, Other tag.
  - The entity's default (`= "tag"`) means a `Category` created in code always has an icon.
- **Icons: a fixed set, no uploads.** The 23 icons of the design's Icon component are SVG files in `wwwroot/images/icons/` (the 12 not already there were extracted from the design file). `Models/CategoryIcons.All` lists them. The form shows them as a grid of radio buttons, and the server **rejects any name not in the list**. That check also stops a hand-made request from pointing `Icon` at another path.
- **Controller:** `CategoriesController` with `Index`, `Create` (GET + POST), `Edit` (GET + POST), `Delete` (GET + POST `DeleteConfirmed`).
  - **Index:** `UserId == null || UserId == userId` (D-32, D-60), built-ins first, then by name; the view splits them into Income and Expense.
  - **Built-ins are read-only (D-32):** `FindOwnCategoryAsync(id)` only finds categories with `UserId == userId`. A built-in has `UserId = null`, so its Edit/Delete pages and POSTs give **404**, exactly like another user's category. The list shows a "Built-in" badge instead of Edit/Delete.
  - **Create:** `/Categories/Create?type=Income` preselects the type; the "New category" tile in each section uses it. Without it, Expense is preselected (the more common kind).
  - **Duplicate names (D-32):** the name is trimmed, then compared with every category the user can see with the same type (built-ins and their own), **ignoring upper/lower case**. A clash gives "There is already an expense category called "Food"." The comparison runs in C# (`StringComparison.CurrentCultureIgnoreCase`) because SQLite's case-insensitive matching only knows Latin letters, so Cyrillic names wouldn't be compared correctly. The same name with the *other* type is allowed (an expense "Gifts" and an income "Gifts"). Another user's category names don't count.
  - **Type locked while in use (D-35):** when transactions use the category, Edit shows the type as a disabled box with "Transactions use this category, so its type can't change." A disabled box isn't submitted, so the current type travels in a hidden field. The server checks again and refuses a different type with an error message; the name, icon and description can still change.
  - **Delete blocked while in use (D-37):** like wallets (D-79). The Delete page says how many transactions use it, and the POST checks again and redirects back.
- **View models (D-51):** `CategoryFormViewModel` (Name, Type, Icon, Description, and `TypeLocked`, which the controller always sets itself) and `CategoryListItemViewModel`. No `Id`, no `UserId` in the form.
- **Design (Categories board):** two sections with a coloured dot (green income, red expense), a grid of centred cards (icon, name, "Built-in" badge or Edit/Delete links), and a dashed "New category" tile per section. The form, Delete page and success messages reuse the Wallets pieces (D-79): `.form-card`, `.confirm-*`, `.alert-success`.
  - **Not in the design, in its style:** the icon picker (`.icon-picker`, `.icon-option`; the selected icon gets a green border) and a style for disabled inputs (`.input:disabled`).
  - The design's sample categories (Interest, Housing, Leisure…) differ from the seed list (D-33); the seed list stays, and only the icons were taken from the board.
- **Checked:** 26 new automated tests (D-100), and headless Firefox screenshots of the list, the form with a duplicate-name error, and Edit with the type locked.

**Alternatives.**
- *Users upload their own icon images:* file storage, size/type checks and security work, for little gain.
- *Icons in a separate table:* would allow adding icons without a code change, but the set comes from the design and changes rarely.
- *Store the icon on the built-ins only, and give custom categories a fixed icon:* the design explicitly offers "an icon you like".
- *Case-sensitive duplicate check:* "Food" and "food" side by side would look like a mistake.

**Trade-offs.**
- Adding a new icon means adding an SVG file and one entry in `CategoryIcons.All`.
- The database's unique index (`UserId, Name, Type`, D-32) is case-sensitive, so the case-insensitive rule lives only in the controller.

---

### D-83 · Transactions pages (phase 5)
**Status:** Done 2026-11-26

**In plain words.** The Transactions page lists every income and expense, newest first, 20 per page, with filters for period, wallet, category and type. Users add, edit and delete transactions. Each one has an amount, a date, a wallet, a category (which decides income or expense) and an optional description. Wallet balances follow automatically, because they are calculated from the transactions (D-31).

**Technical detail.**
- **Controller:** `TransactionsController` with `Index` (list + filters + pages), `Create` (GET + POST), `Edit` (GET + POST), `Delete` (GET + POST `DeleteConfirmed`).
- **Ownership (D-60).** A transaction has no `UserId` of its own; it belongs to whoever owns its wallet. Every query starts from `Transactions.Where(t => t.Wallet.UserId == userId)`; `FindOwnTransactionAsync(id)` returns `null` (→ 404) for someone else's transaction.
  - **The submitted `WalletId` and `CategoryId` are checked too**, on Create *and* Edit: the wallet must be the user's, the category built-in or the user's. Otherwise the form comes back with "Choose one of your wallets." / "Choose one of your categories." and nothing is saved. Without this, a hand-made form could put a transaction into another user's wallet, or move one there.
- **Filters (D-56):** query-string parameters `from`, `to`, `walletId`, `categoryId`, `type`, `page`, so a filtered list can be bookmarked or linked to (the wallet cards' **Transactions** link uses `?walletId=…`). All are optional and combine with AND.
  - Dates: `from`/`to` both included (D-41). Type: `t.Category.Type` (D-35).
  - A filter with another user's wallet or category simply finds nothing, because the ownership condition is always there.
  - **Applied as soon as a filter changes** (the design has no Apply button): `site.js` submits the form on `change`, and first disables empty fields so the address stays short (`/Transactions?Type=Expense`). It re-enables them on `pageshow`, in case the Back button restores the page from the browser's cache. Without JavaScript, an **Apply** button appears (`<noscript>`).
- **Paging:** 20 per page, newest date first, and for the same date the most recently added first (`ThenByDescending(t => t.Id)`). "Showing 21–25 of 25 transactions", Previous/Next links that keep the filters. An out-of-range `page` is clamped to the first/last page. Counting and paging run in SQL (`Count`, `Skip`, `Take`); this is safe with SQLite because they don't compare decimals (D-40, D-50).
- **Reading only what's shown:** the list uses one projection (`ToListItem`, an `Expression`), so EF reads just the needed columns (date, description, amount, category name/icon/type, wallet name) in one SQL query with joins, and the same projection serves the Delete page.
- **Form (`TransactionFormViewModel`, D-51):** Amount, Date, WalletId, CategoryId, Description. No `Id`, no `CreatedAt`.
  - **Amount (D-36):** `decimal?`, so the box starts empty instead of showing 0. Required, `[Range(0.01, 1 000 000 000)]`, "Enter an amount greater than 0." (the design's wording), and the controller adds "Use at most 2 decimal places." for e.g. 12.345 (D-40). The box is `type="text"` with `inputmode="decimal"` (a number keyboard on phones), **not** `type="number"`: a number input only accepts a dot, which would break Bulgarian amounts like `45,90` later (D-52). It always shows two decimals (`asp-format="{0:0.00}"`).
  - **Date:** `DateOnly`, rendered as `<input type="date">` (D-41); a new transaction starts with today's date.
  - **Wallet:** preselected from `?walletId=` when it's the user's own, otherwise the first wallet. With no wallets at all (possible after deleting them, D-79), the page says "You need a wallet before you can add a transaction." with a **New wallet** button instead of the form.
  - **Category:** a dropdown grouped into **Income** and **Expense** (`<optgroup>`, D-35), built-in and own categories together, starting at "Choose a category" (required: "Choose a category so this shows up in your reports.").
  - **Description:** optional, max 200 (D-34). The design's help text says 120; 200 is kept to match the database column.
  - The dropdown lists are marked `[BindNever, ValidateNever]`: they're filled by the controller, never read from the form.
  - `CreatedAt = DateTime.UtcNow` is set by the server on Create (D-39) and never changed by Edit.
- **Display:** income `+320.00 €` in green, expenses `−54.80 €` in red with a real minus sign (U+2212); dates as `21 Oct 2026`; the description, or the category name when there is none.
- **Unicode output.** `Program.cs` sets `WebEncoderOptions` to `UnicodeRanges.All`. Razor's default encoder turns every non-Latin character into a code (`€` → `&#x20AC;`, and every Cyrillic letter likewise). Browsers show them correctly either way, but pages become larger and harder to read and test, and the Bulgarian UI (D-91) would be all codes. `<`, `>`, `&`, `"` and `'` are still encoded, so XSS protection (D-63) is unchanged; a test proves `<script>` in a description is shown as text.
- **Design (Transactions, Transactions empty state, Add transaction, Delete transaction boards):** filter bar with a segmented All/Income/Expense control (`.seg`), the list as a CSS-grid table (`.tgrid`) that scrolls sideways on narrow screens, the "No transactions yet" card with its illustration, the narrow form page with a back link and the big amount box with a € sign (`.amount-group`), and the Delete page (reusing `.confirm-*`).
  - **Not in the design, in its style:** "No transactions match these filters" (the empty card reworded, with **Reset filters**), the no-wallet notice, and the disabled look of Previous/Next.
- **Checked:** 28 new automated tests (D-100), and headless Firefox screenshots of the empty state, the list, a filtered list, the form with errors, Delete, the updated wallet balances, and the list at 390 px.

**Alternatives.**
- *A `UserId` column on `Transaction`:* faster ownership checks without a join, but the same fact would be stored twice and could disagree with the wallet's owner. The join is cheap.
- *Filters sent with POST:* not bookmarkable, and refreshing would ask to resend the form.
- *Showing the current month by default* (as the design's example does): hides older transactions until the user changes the dates. The list shows everything, newest first, and the period filter narrows it.
- *Infinite scrolling instead of pages:* needs more JavaScript, and "page 2" can't be linked to.

**Trade-offs.**
- The filters apply on every change, so choosing a period means two page loads (From, then To). It's fast, and matches the design's lack of an Apply button.
- On narrow screens the table scrolls sideways (as in the design) instead of turning into cards.

---

### D-84 · Our own error pages ("Page not found" and others)
**Status:** Done 2026-11-26

**In plain words.** When a page doesn't exist (a mistyped address, a link to a page that isn't built yet such as Profile, or a record that isn't yours), the app shows its own "Page not found" page, with the navbar and the site's look, instead of the browser's plain error screen. Other errors get the same kind of page with a fitting message.

**Technical detail.**
- **How it's connected:** `app.UseStatusCodePagesWithReExecute("/Home/HttpStatus", "?code={0}")` in `Program.cs`. When a request ends with an error status and **no content** (e.g. `return NotFound()` in a controller, or an address no page answers), this middleware runs the request again internally at `/Home/HttpStatus?code=404`. The browser never sees a redirect: the address bar keeps the address the user asked for.
- **`HomeController.HttpStatus(int code)`** shows `Views/Shared/StatusPage.cshtml` and sets `Response.StatusCode = code`, so the response **stays a 404** (not 200). That matters for browsers, search engines and the tests.
  - `[IgnoreAntiforgeryToken]`: the re-run keeps the original method, so a form POST to a missing page arrives here as a POST. Without the attribute, the global anti-forgery filter (D-61) would answer 400 instead of showing the page.
  - `[AllowAnonymous]` comes from `HomeController` (D-62).
- **Messages** (`StatusPageViewModel.For(code)`): 404 "Page not found"; 400 "That didn't work" (e.g. an expired form); 403 "No access"; anything else "Something went wrong".
- **Unexpected errors (exceptions):** outside Development, `UseExceptionHandler("/Home/Error")` shows the same page with "Something went wrong", status 500, and the request ID (to find the error in the server log). In Development, ASP.NET's detailed error page is shown instead, as before. The template's `Error.cshtml` and `ErrorViewModel` (with its developer-oriented text) were removed.
- **Someone else's record looks exactly like a missing one:** both return `NotFound()` (D-60), so both get the same page and status. A test checks this.
- **Navbar:** the error page is rendered by `HomeController`, so `_Layout.cshtml` now marks **Dashboard** as current only for `Home/Index`, not for every Home action.
- **Logged-out visitors** asking for an unknown address are still sent to Log in first (fallback policy, D-62); after logging in they see this page.
- **Design:** not in the design. Built from the "No transactions yet" card (D-83): the green circle shows the code (404), with the coins and piggy icons; **Go to the home page**, plus **Transactions** when logged in.

**Alternatives.**
- *`UseStatusCodePagesWithRedirects`:* sends the browser to a separate error address. The address bar then changes and the final status is 200, which hides the error from browsers and tools.
- *A catch-all route (`{*path}`) for unknown addresses:* only covers addresses with no page, not `NotFound()` from controllers.

**Trade-offs.** A missing CSS or image file also gets this HTML page as its (404) response; browsers ignore it for files, so nothing visible changes.

---

### D-85 · First Reports page: totals, expenses by category, doughnut (phase 6)
**Status:** Done 2026-11-26

**In plain words.** The Reports page shows, for a chosen period and optionally one wallet: total income, total expenses, the net result, and where the money went, as a doughnut chart next to a table with each category's amount and percentage. The period buttons are This month (the default), Last month, This year and Custom (any two dates). This covers both must-have features, reports and charts, in a first version; the month-by-month comparison and the balance line chart come next (phases 7–8).

**Technical detail.**
- **Controller:** `ReportsController.Index(period, from, to, walletId)`. All four are query-string parameters, so a report can be bookmarked (D-80).
  - One database query: the user's transactions (`t.Wallet.UserId == userId`, D-60) in the period, optionally one wallet, with their categories. The sums are then done in C# (D-50). Asking for another user's wallet simply finds nothing.
- **`Services/ReportPeriod.Resolve(key, from, to, today)`** turns the button into dates: this month = 1st to last day (leap years included); last month = the whole previous month (in January: December of the year before); this year = 1 Jan to 31 Dec; custom = the two dates (missing → this month, reversed → swapped). Unknown values mean this month. `today` is a parameter, not read from the clock inside, so tests can use fixed dates.
- **`Services/ReportCalculator`** (pure arithmetic, unit-tested, D-100):
  - `Build(transactions)` → income, expenses, net, and the expenses grouped by category, biggest first.
  - **Percentages:** category ÷ all expenses × 100, rounded to 1 decimal (halves up). No expenses → 0 %, never a division by zero (D-80). Because each is rounded, they may add up to 99.9 or 100.1; the table's total row says 100 %.
  - `ChartSlices(rows)`: **at most 7 slices**. With more categories, the 6 biggest keep their slice and the rest are joined into a grey "Everything else". The table still lists every category; its rows that went into "Everything else" get the same grey dot.
- **Chart.js 4.6.1** (MIT), served from `wwwroot/lib/chart.js/dist/chart.umd.min.js`, with its licence in `wwwroot/lib/chart.js/LICENSE.md` (D-81).
  - Taken from the official npm package; its SHA-1 checksum was compared with the one npm publishes. 4.6.1 rather than the newest 4.6.2, which was only three days old at the time.
  - Loaded only on the Reports page, and only when there is something to draw.
- **Data into the chart (D-81):** the view writes the slices as JSON into `<script type="application/json" id="expense-chart-data">` with `Json.Serialize`, and `wwwroot/js/reports.js` reads it and draws the chart. No extra request, and no JavaScript mixed into the view. `Json.Serialize` escapes `<`, `>` and `&` (as `<`…), so a category called `</script>` can't end the tag early; a test checks this (D-63).
  - The tooltips show the amount and percentage **already formatted by the server** ("412.60 € · 22.5%"), so they match the table exactly.
- **Chart look:** a doughnut with the ring thickness of the design (66 % hole), a 2px white gap between slices, no legend (the table, with a colour dot per row, is the legend), a dark tooltip, a short animation, and **no animation for users whose system asks for reduced motion** (`prefers-reduced-motion`).
  - The canvas has `role="img"` and an `aria-label` listing every slice with its percentage; the table has a caption for screen readers.
- **Colours:** the design's 7 category colours, assigned biggest-first (`ReportViewModel.SliceColors`); grey `#9DB0A6` for "Everything else" only.
  - **Checked with a colour-palette validator** (OKLab colour distance), not by eye: neighbouring colours stay distinguishable for protanopia, deuteranopia and tritanopia (worst pair ΔE 14.1; target ≥ 8) and for normal vision (worst ΔE 18.7).
  - Four colours (light green, light blue, yellow, pink) have less than 3:1 contrast against white. Telling them apart doesn't depend on that contrast, but the validator's rule for that case is that every number must also be readable as text, and the table provides that. The validator also flags some of the design's colours as outside its preferred lightness/saturation band; that's a style rule of the validator's reference palette, and the design's colours were kept.
- **Empty period:** "No expenses in this period." instead of the chart and table; the totals still show (e.g. income only).
- **Signs:** income `+`, expenses `−` (a real minus sign); the net is green when ≥ 0, red when below. In the HTML, ASP.NET always writes `+` as `&#x2B;`; browsers show it as `+`.
- **Design (Reports board):** the period label as eyebrow ("October 2026"), the period chips, the wallet dropdown, the three summary cards (the Net card tinted green), and the "Expenses by category" card with chart and table. The board's "Income vs. expenses" and "Balance over time" cards followed the same day (D-86).
  - **Not in the design:** the From/To boxes that appear when Custom is chosen (they reload the report on change, like the transaction filters, D-83).
- **Checked:** 23 new automated tests (D-100): 7 for the calculator, 9 for the periods, 7 for the page. Also headless Firefox screenshots of the report at 1280 px and 390 px, with the chart drawn.

**Alternatives.**
- *Summing in SQL with `GroupBy`:* SQLite stores decimals as text and can't add them reliably (D-40, D-50).
- *Colours fixed per category* (Food always green, …) instead of biggest-first: steadier between periods, but custom categories would need colours too, and two categories could end up with similar colours side by side. Biggest-first is how the design does it, and the table always shows which is which.
- *Chart.js from a CDN:* simpler, but needs internet and tells a third party who visits (D-81).

**Trade-offs.**
- A category's colour can change between periods, because colours follow the order of size.
- Very small slices are hard to hover; the table has the exact numbers.

---

### D-86 · Reports: income vs. expenses per month and balance over time (phase 7, and the chart part of phase 8)
**Status:** Done 2026-11-26

**In plain words.** Below "Expenses by category", the Reports page now has the design's two other cards. **Income vs. expenses** compares the two, month by month, as pairs of bars plus a table with each month's net result. **Balance over time** shows how much money there was in total at the end of each month, as a line plus a table with the change from month to month. Both cover the last 6 months up to the chosen period, and follow the wallet filter. With this, the Reports page is complete; only the Dashboard is left from phase 8.

**Technical detail.**
- **Which 6 months:** `ReportCalculator.FirstMonth(periodTo, today)`: the 6 months ending with the chosen period's last month, but **never past the current month**. For "This month" that's the last 6 months; for "Last month" the 6 before; for "This year" (which ends 31 December) still the 6 up to now, so there are no empty future months. The card shows the span, e.g. "May – Oct 2026" or "Nov 2025 – Apr 2026".
- **`Monthly(transactions, firstMonth)`:** income and expenses for each of the 6 months. Net = income − expenses. A quiet month *between* transactions gives 0 and still appears, so gaps are visible.
- **History starts with the first transaction** (*changed 2026-11-26 after testing with real use*). Months that end before the user's first transaction (in the chosen wallet, if one is chosen) are left out of **both** monthly cards. Before, a user who started in November saw May–October as months with 0 € income and expenses, and in "Balance over time" with their full starting balance, which looked like history that never happened. Wallets don't record when they were added, so the first transaction is the best available sign of when tracking began. The card's eyebrow still names the whole 6-month window it looked at (e.g. "Jun – Nov 2026").
- **`BalanceByMonth(startingBalance, transactions, firstMonth)`:** the balance at the end of the month **before** the 6 (the starting point, as in the design) and of each of the 6, from the first transaction's month on (see above); the first row shown has no change. The balance at a month's end = the wallets' starting balances + all income − all expenses dated up to that day, the same formula as a wallet's current balance (D-31). Change = this month's balance − last month's; none for the first row.
  - The starting balance is the sum of `InitialBalance` of all the user's wallets, or of the selected one.
- **One database query for the whole page:** the user's transactions (D-60) up to the last day any card needs (the later of the period's end and the 6th month's end), maybe for one wallet, with their categories. The category card then takes the period's part in C#, the monthly card the 6 months, and the balance everything (D-50). The wallets are loaded once, for both the dropdown and the starting balances.
- **Charts (Chart.js, D-81), drawn by `wwwroot/js/reports.js` from JSON blocks, like the doughnut (D-85):**
  - **Grouped bars:** income solid green, expenses red **with light diagonal stripes**, both from the design. The stripes are needed for accessibility, not just looks: a colour-palette validator gives plain green vs. red a distance of only ΔE 3.4 for red-blind (protanopia) vision, below the safe minimum, and 15.4 with the stripes, which make the expense bars lighter overall. The stripes are a Chart.js *pattern*, drawn once on a small canvas tile. The legend above the chart is HTML, with a striped swatch to match (a CSS gradient).
  - Bars start at 0 and have 4px rounded tops; hovering a month shows both values in one tooltip, already formatted by the server.
  - **Line:** green, 3px, light-green area underneath, white dots, and a larger lime dot with its value written next to it for the latest month (as in the design). A thin vertical line follows the mouse so it's clear which month the tooltip belongs to. Because the area is filled down to 0, the axis starts at 0 (the design's example starts at 8,000); starting at 0 keeps the slope honest.
  - Axis numbers use the page's language for thousands separators (`Intl.NumberFormat`), ready for Bulgarian (D-91).
  - Reduced motion is respected, as for the doughnut.
- **Accessibility:** each chart has `role="img"` and an `aria-label` describing it (e.g. every month's income and expenses), and a table with the same numbers beside it. Amounts in tables never wrap; on a phone the tables scroll sideways.
- **Empty states:** no transactions in the window → "No transactions in these months." instead of the bars, and "No transactions yet, so there is no history to show…" instead of the line.
- **Few months:** points sit in the middle of their month's slot (`offset` on the x axis), so a single month isn't stuck to the chart's edge; the last point's label moves to the right of the point if it wouldn't fit on the left; bars are at most 40px wide.
- **Zero** is written `0.00 €`, without a + or − sign.
- **Chart.js is loaded on every Reports page view**, even when all three cards show their empty message (simpler than tracking which charts are present; the file is cached after the first load).
- **Checked:** 9 new automated tests (D-100): 5 calculator tests (the 6-month window incl. "this year" and New Year, monthly sums with an empty month, the balance's starting point and running total) and 4 page tests (monthly table and net, balances from wallets' starting balances with and without the wallet filter, the empty message, another user's wallet never counted). Headless Firefox screenshots of the whole page at 1280 px and 390 px, with six months of sample data.

**Alternatives.**
- *The months of the chosen period* instead of a fixed 6: "This month" would give a single bar, and a custom range of years would give dozens. A fixed window that follows the period stays readable.
- *Storing month-end balances:* faster to read, but it would have to be rewritten whenever an old transaction changes, the same reasoning as D-31.
- *Two y-axes in one chart* (amounts and balance): mixes scales and misleads; two separate charts instead.

**Trade-offs.**
- ~~**Balance history assumes the starting balances were there from the first transaction on.** … A `CreatedAt` on `Wallet` would fix that too.~~ *Fixed 2026-11-26 by D-88:* each wallet's starting balance counts from the day it was added, and the history starts when tracking began.
- The balance adds up every transaction since the beginning on each page view; at personal-finance volumes this takes milliseconds.

---

### D-87 · Dashboard: the logged-in home page (rest of phase 8)
**Status:** Done 2026-11-26

**In plain words.** After logging in, the home page (`/`) is your Dashboard: the total balance across all wallets, this month's income, expenses and net result, a doughnut of this month's expenses with a legend, and your five latest transactions. Every card links to the page with the details. Visitors who aren't logged in still see the landing page at the same address.

**Technical detail.**
- **Same address, two pages:** `HomeController.Index` returns the landing page (`Index.cshtml`) for visitors and `Dashboard.cshtml` for logged-in users (`User.Identity.IsAuthenticated`). `HomeController` stays `[AllowAnonymous]` (D-62) and now asks for `AppDbContext` and `UserManager` like the other controllers. The navbar's **Dashboard** link already pointed to `/` (D-77).
  - The landing page's temporary logged-in buttons (Add transaction / Transactions instead of Sign up / Log in) were removed again: logged-in users never see the landing page now.
- **Data (D-60: only the user's own):**
  - One query loads the user's wallets with their transactions and categories. From it come the **total balance** (each wallet's `BalanceCalculator.CurrentBalance`, D-31, summed), the **wallet count**, and **this month's** transactions (filtered in C#, D-50). This month = `ReportPeriod.Resolve(ThisMonth, …)` (D-85).
  - `ReportCalculator.Build` gives this month's income, expenses, net and expenses by category; `ChartSlices` gives the doughnut (at most 7 slices, D-85).
  - A second, small query gets the **5 latest transactions** (newest date first, then newest added), using the shared `TransactionListItemViewModel.FromTransaction` projection, which moved there from `TransactionsController` so the Transactions list, the Delete page and the Dashboard share one definition.
- **Cards (Dashboard board):**
  - **Total balance** (dark green, "Across 2 wallets") → Wallets.
  - **This month's income** ("2 transactions") → the Transactions list filtered to this month and Income.
  - **This month's expenses** ("Across 6 categories") → the same list filtered to Expense.
  - **Net** ("Income minus expenses") → Reports.
  - The hover arrow (`.lift`) is white on the dark card (`.lift-dark`).
- **Expenses by category:** the same doughnut as on Reports, drawn by the same `reports.js` from the same kind of JSON block, with the same colours (`ReportViewModel.SliceColor`, now shared). The design shows a **legend with amounts** instead of a table; it lists every slice with its amount, so the chart still has a text version (D-81). The canvas has an `aria-label` with every slice's percentage.
- **Latest transactions:** icon, description (or category name), "21 Nov · Food · Card", and the signed amount in green or red. Each row opens that transaction's Edit page; **View all** opens the Transactions list.
- **Empty states:** "No expenses yet this month." instead of the chart (Chart.js isn't even loaded then), and "No transactions yet." with an **Add your first one** button instead of the list.
- **Checked:** 7 home-page tests (D-100), replacing the 2 earlier ones: the landing page for visitors; the Dashboard (highlighted in the navbar, no Sign up/Log in) for users; this month's numbers and the total balance, with a transaction from last month counted in the balance but not in this month; the 5 newest transactions in order; empty states for a new user; another user's wallets and transactions never shown; the cards' links. Headless Firefox screenshots at 1280 px and 390 px.

**Alternatives.**
- *A separate `/Dashboard` address with a redirect from `/` after login:* one more address and redirect, for no benefit; the navbar already treats `/` as the Dashboard.
- *Reusing the Reports page's table instead of the legend:* the design's legend is more compact for a dashboard; the Reports page keeps the full table.

**Trade-offs.** Loading every transaction of every wallet for the total balance grows with the history; at personal-finance volumes this is fast (D-31, D-50).

---

### D-88 · Wallets remember when they were added (`Wallet.CreatedAt`)
**Status:** Done 2026-11-26. Migration `AddWalletCreatedAt`.

**In plain words.** Every wallet now records the moment it was added to the app. The Reports page uses this for its history: a wallet's starting balance only counts from the month it was added, and the history begins when the first wallet was added. Before, a wallet added in September with 5,000 € made it look as if the 5,000 € had been there since spring. This was the trade-off noted in D-86.

**Technical detail.**
- **Database:** new column `CreatedAt` (`DateTime`, UTC, D-39) on `Wallets`. It is set to `DateTime.UtcNow` by `WalletsController.Create`, and to the user's own `CreatedAt` for the default Cash wallet made at sign-up (D-30). It isn't on the form, so it can't be changed (D-51).
- **Migration `AddWalletCreatedAt`:** adds the column, plus hand-written SQL that gives wallets that already exist a real date instead of the year 1: their owner's registration time, or the date of the wallet's first transaction if that is earlier. Tried on a copy of a development database first.
- **When a wallet "begins":** the day it was added, or its first transaction's date if that is earlier (a transaction entered for a past date). `ReportCalculator.TrackingStart(wallets, transactions)` = the earliest beginning among the shown wallets (all, or the one chosen in the wallet filter).
- **Balance over time (`BalanceByMonth(wallets, transactions, firstMonth)`):** at each month's end, the starting balances of the wallets that had begun by then + all income − all expenses up to that day. Months that ended before tracking began are left out.
- **Income vs. expenses (`Monthly(transactions, firstMonth, trackingStart)`):** months that ended before tracking began are left out. This replaces D-86's "from the first transaction" rule: a user who added a wallet in August but whose first transaction is in October now sees August and September as quiet months (true: they were tracking, nothing happened), not as missing.
- **Checked:** the calculator tests were rewritten for the new rule (tracking start, a wallet added later counting only from then, months before tracking left out, no wallets), plus a page test where a Savings wallet added in mid-September joins the balance in September. 127 tests pass.

**Alternatives.**
- *Keep D-86's first-transaction rule only:* simpler, but a later wallet's starting balance would still appear in earlier months.
- *A separate "opening date" field on the wallet form:* more control, but one more thing to fill in, and most people add a wallet the day they start tracking it.

**Trade-offs.** Wallets that existed before this change got an estimated date (registration or first transaction).

---

### D-89 · Profile page
**Status:** Done 2026-11-26

**In plain words.** **Profile** (in the Manage menu and the user menu) shows your name and email, and lets you change your full name, workplace and preferred bank. The email can't be changed here, because it's your login; below the form, links lead to changing the password or email and to downloading or deleting your data.

**Technical detail.**
- **`ProfileController`** with `Index` (GET shows the form, POST saves). There is **no ID in the address**: the page always loads the logged-in user (`UserManager.GetUserAsync(User)`, from the login cookie), so there is no way to ask for someone else's profile (D-60).
- **`ProfileFormViewModel` (D-51):** `FullName` (required, max 100), `WorkPlace` and `PreferredBank` (optional, max 100, D-22). `Email` and `SavedName` are `[BindNever]`: shown on the page, never read from the form, so a hand-added `Email` field changes nothing (a test checks this).
- **Saving** goes through `UserManager.UpdateAsync`, not `AppDbContext`, so Identity keeps its own bookkeeping (e.g. the security stamp) consistent. Names are trimmed; empty optional fields are stored as empty (`null`).
- The header (avatar with initials, name, email) shows the **saved** name, not the one being edited, so an invalid edit doesn't change it. Initials come from one shared helper, `ProfileFormViewModel.Initials`, also used by the navbar's user menu; it copes with an empty name.
- After saving, the navbar greets the user with the new first name on the next page.
- **Design (Profile board):** narrow page, the card with avatar header, the read-only email box (`.input[readonly]`) with its help text, "(optional)" notes. **Not in the design:** the "Login and security" card with links to Identity's Change password, Change email and Personal data pages (D-90), using the menu's `.pfm-item` look.
- **Checked:** 7 tests (D-100): login required; own details shown with initials; saving updates the database and the navbar name; empty optional fields; full name required (and an invalid save doesn't change anything); email can't be changed through the form; two users never see or change each other's profile.

**Alternatives.** *Editing the name on Identity's Manage page:* would need scaffolding that page for the extra fields; a small page of our own is simpler and matches the design.

---

### D-90 · Account pages: the site's design, account deletion that works, data download
**Status:** Done 2026-11-26

**In plain words.** The pages for the login itself (change password, change email, download or delete your data, log out, "account locked") now look like the rest of the app, with tabs between them. Deleting your account now really works and removes all your wallets, categories and transactions with it. "Download your data" gives a file with everything you've entered. Changing your email asks for your password instead of sending an email (the app can't send email).

**Technical detail.**
- **Scaffolded** (D-74) with `dotnet aspnet-codegenerator identity -dc PersonalFinanceManager.Data.AppDbContext --files "Account.Logout;Account.Lockout;Account.AccessDenied;Account.Manage.Index;Account.Manage.ChangePassword;Account.Manage.Email;Account.Manage.PersonalData;Account.Manage.DownloadPersonalData;Account.Manage.DeletePersonalData;Account.Manage.TwoFactorAuthentication"`.
  - **The scaffolder's side effects were undone again** (same gotcha as for Register, D-71): a second `AppDbContext` for SQL Server in `Areas/Identity/Data/`, a SQL Server connection string in `appsettings.json`, an extra `using` in `Program.cs`, and `ScaffoldingReadMe.txt`.
  - The copies were generated for `IdentityUser`; every one now uses `ApplicationUser` (D-22).
  - The two-factor page was deleted again: setting up an authenticator app isn't offered, so it isn't linked (the package's own page still exists at its address).
- **Layout:** `Account/Manage/_Layout.cshtml` (a file in the app takes priority over the package's) puts the pages in the site's layout as a narrow page with the eyebrow "Your account", the page title, and **tabs** (`_ManageNav.cshtml`, the Reports page's chip style): Profile · Password · Email · Personal data. `_StatusMessage.cshtml` shows Identity's messages ("Your password has been changed.") as the site's green or red alert. The navbar highlights **Manage** on these pages.
- **Manage → Profile** (`/Identity/Account/Manage`) just forwards to the app's own Profile page (D-89); Identity's version (username and phone number) isn't used.
- **Change password:** Identity's logic, the site's form. The new password's minimum length was 6 in the scaffolded copy; it's 8 now, the same as at sign-up (D-75), with the same help text.
- **Change email (replaced):** Microsoft's version emails a confirmation link to the new address, which can't work without an email service (D-95). Ours asks for the **current password** and then changes the email **and the login name** directly (`SetUserNameAsync` + `SetEmailAsync`), renews the login cookie (`RefreshSignInAsync`), and refuses an email another account already uses. Trade-off: nobody checks that the new address really belongs to the user.
- **Personal data:** one card with **Download** and **Delete account**.
  - **Download (GDPR):** a JSON file with the profile (every `[PersonalData]` property: Identity's own plus `FullName`, `WorkPlace`, `PreferredBank`, `CreatedAt`, now marked in `ApplicationUser`) and the user's wallets, own categories and transactions (`UserDataService.ExportAsync`).
  - **Delete account:** an "Are you sure?" page (D-79's style) that asks for the password, then calls **`UserDataService.DeleteAllAsync`**: inside one database transaction it deletes the user's transactions, then wallets, then own categories, then the user, as planned in D-37; if any step fails, nothing is deleted. Then it logs the user out.
  - **Why this matters:** Microsoft's page only calls `UserManager.DeleteAsync`. Here that fails with a foreign-key error as soon as the user has a transaction (`Restrict` on `Transaction → Wallet`, D-37). This was checked: with Microsoft's call swapped back in, the deletion test gets a server error.
  - `UserDataService` is registered in `Program.cs` (scoped, like `AppDbContext`); `UserManager` uses the same `AppDbContext` instance, so its delete is part of the same transaction.
- **Log out, Locked out, No access:** small cards in the Log in page's style (`.auth-card`). "Locked out" explains the 5-minute lockout (D-76). The scaffolded Logout page got `[AllowAnonymous]` (D-62 gotcha), so "You're logged out" can show to a logged-out visitor.
- **Checked:** 12 tests (D-100) in `AccountTests`, including the one D-100 asked for: deleting a user removes all their data and leaves another user's untouched. Others: forwarding to Profile, layout and tabs without two-factor, changing the password (and the 8-character minimum), changing the email (wrong password, success incl. login name, an email already in use), the download containing only the user's own data, a wrong password deleting nothing, and the public Log out / Locked out pages. Headless Firefox screenshots of Profile, Change password, Personal data, Delete account and Locked out.

**Alternatives.**
- *Only restyling the package's pages with CSS:* would keep Bootstrap's markup, and wouldn't fix account deletion.
- *Keeping email confirmation:* needs an email-sending service (D-95).

---

## 13. Glossary

| Term | Meaning |
|---|---|
| **Entity** | A C# class mapped to a database table (e.g. `Transaction`). |
| **DbContext** | EF Core's object representing a session with the database. |
| **DbSet** | A property on the DbContext representing one table. |
| **Migration** | A versioned script that changes the database structure. |
| **Foreign key (FK)** | A column pointing at a row in another table (e.g. `Transaction.CategoryId`). |
| **Index** | A database structure that speeds up lookups on a column. |
| **Seed data** | Rows created automatically with the database (e.g. built-in categories). |
| **Dependency injection (DI)** | The framework creates objects (like `AppDbContext`) and hands them to the classes that need them, instead of those classes creating them. |
| **Scoped lifetime** | One instance per web request. |
| **Middleware** | A step in the request pipeline (routing, authentication, ...). |
| **Model binding** | MVC filling C# objects from form fields and URL values. |
| **View model** | A class shaped for one page or form, separate from the entity. |
| **Tag helper** | Razor syntax like `asp-for` that generates HTML attributes (names, validation data). |
| **CSRF** | An attack where another site makes your browser submit a request to ours. |
| **XSS** | An attack where user-entered text is executed as script on the page. |
| **IDOR** | Accessing someone else's data by changing an ID in a request. |
| **Over-posting** | Submitting extra form fields that the server binds by mistake. |
| **Hashing (passwords)** | A one-way transformation; the password can be checked but not recovered. |
| **LTS** | Long-Term Support: a version that gets fixes for an extended period. |
| **GDPR** | The EU's data protection regulation. |
| **Wallet** | A place where the user's money sits: cash, a bank account, savings, or a card (D-73). Not to be confused with the user's login account. |
| **Automated test** | Code that runs part of the application and checks the result, so bugs are caught by running `dotnet test` instead of by hand. |
| **Scaffolding** | Copying a page that a library provides (e.g. Identity's Register page) into our project as editable source files. |
| **Fallback policy** | The authorization rule applied to every page that doesn't declare its own. |
| **Partial view** | A piece of a page in its own `.cshtml` file (name starts with `_`), included by other pages with `<partial name="..." />`, e.g. `_WalletForm`. |
| **TempData** | A value kept for exactly one following request; used to show a message after a redirect. |

---

## Change log

| Date | Change |
|---|---|
| 2026-10-22 | Document created. Recorded existing foundation (D-01 – D-14), repository clean-up (D-15 – D-17), and the planned design for the core requirements (D-20 – D-95). Open: D-70, D-71, D-72. |
| 2026-10-22 | Plan review. Added **D-100** (automated tests; new section 11, later sections renumbered). |
| 2026-10-22 | **D-33** corrected: built-in IDs 1–12 are not a reserved range; built-in = `UserId` null. |
| 2026-10-22 | **D-37**: user deletion is now explicit and ordered in one database transaction (cascades alone would hit the Restrict rule). |
| 2026-10-22 | **D-52**: documented the jQuery Validation decimal-comma pitfall and its fix (`validation-culture.js`, phase 9). |
| 2026-10-22 | **D-62**: switched to a global fallback authorization policy with `[AllowAnonymous]` on public pages. |
| 2026-10-22 | **D-70** decided (keep accounts) and default "Cash" account added to **D-30**. **D-71** decided (scaffold Register; `dotnet-aspnet-codegenerator` 10.0.2 added to the tool manifest, **D-15**). **D-72** partly decided (fallback policy now; query filters still open). |
| 2026-10-22 | **D-73**: "accounts" (money containers) renamed to **wallets** throughout the documentation: `Account` → `Wallet`, `AccountType` → `WalletType`, `AccountId` → `WalletId`, `AccountsController` → `WalletsController`. Updated D-05, D-09, D-10, D-11, D-30, D-31, D-34, D-37, D-47, D-50, D-51, D-56 (naming note replaced), D-60, D-80, D-90, D-95, D-100, D-70 (note added), D-71, and the glossary. The code is renamed in phase 1. |
| 2026-10-22 | Phase 1 started. Written: `ApplicationUser` (D-22), `Wallet`, `WalletType`, `Category`, `TransactionType`, `Transaction` (D-30, D-32, D-34), and the new `AppDbContext` inheriting `IdentityDbContext` (D-21) with relationships, delete rules, indexes and seed data (D-33, D-37). D-38 recorded the style choice: attributes for simple per-property rules, `OnModelCreating` for the rest. D-10 marked replaced, D-11 updated. The old migration hasn't been replaced yet (D-45). |
| 2026-10-23 | Phase 1 continued. `Program.cs` now configures Identity, Razor Pages, the anti-forgery filter, the fallback policy and startup migrations (**D-12, D-46, D-61, D-62** done). `[AllowAnonymous]` added to `HomeController`. Migration reset done (**D-45**). `_LoginPartial.cshtml` was added earlier than planned because Identity's pages require it (**D-20**). Known gap: registering fails until the Register page is scaffolded with FullName (phase 2, D-71). |
| 2026-10-23 | **D-74**: Identity pages use the default design for now; a custom design replaces them later through scaffolding (planned with phase 9). |
| 2026-10-23 | Register page scaffolded (**D-71**, in progress). Added the development-only packages `Microsoft.VisualStudio.Web.CodeGeneration.Design` 10.0.2 and `Microsoft.EntityFrameworkCore.Tools` 10.0.12 to the Web project; they are removed at the end of phase 9 (**D-15**). Undid the scaffolder's unwanted changes (duplicate SQL Server `AppDbContext`, connection string, `using` line). |
| 2026-10-23 | Registration works (**D-20**, **D-71** done): FullName field, `CreatedAt`, and the default "Cash" wallet (**D-30**) on registration. Added `[AllowAnonymous]` to the scaffolded `RegisterModel`; the gotcha is documented in **D-62**. |
| 2026-10-23 | Design pass 1 (**D-77**): barebone Home, Log in, Sign up and navbar built from `Personal Finance Manager.html`. Login page scaffolded early (**D-74**), with "Remember me", lockout turned on, and Forgot/Resend/external-login links removed (**D-76**). Password rules: at least 8 characters plus Identity's character rules (**D-75**). Found and documented that Microsoft's Login template disables lockout (**D-20**). |
| 2026-10-23 | Design pass 2 (**D-78**): the design's CSS added (`site.css`), Inter self-hosted (Latin + Cyrillic, with OFL licence), the six feature icons as SVG files, and navbar behaviour in `site.js`. Bootstrap removed from the layout. **D-62 corrected:** static files were behind the login rule; fixed with `MapStaticAssets().AllowAnonymous()`. |
| 2026-10-23 | Docs review: statuses brought in line with the code. D-21/22/30/32/33/34 are in the database since the migration reset; D-73 is applied to code; D-39 is partly done; D-11 notes the primary constructor; D-74 notes that Login/Register got the custom design early. Section 12 renamed "Later decisions (D-70 onwards)". |
| 2026-10-22 | Roadmap: a minimal report + one chart (phase 6) now comes right after transactions, so both must-haves exist early; later phases renumbered (README). |
| 2026-11-26 | Phase 3 (Wallets) done: **D-79** added (list with balances and total, create, edit, delete blocked while transactions exist, the design's Accounts and Delete boards, four wallet-type icons). Test project created (**D-100** done, 20 tests; corrected: `public partial class Program` isn't needed on .NET 10; gotcha about `IDbContextOptionsConfiguration` documented). **D-31, D-53** done; **D-50, D-51, D-52, D-54, D-55, D-60** in use; **D-37, D-56** progressed; D-73 status updated. Glossary: partial view, TempData. |
| 2026-11-26 | Phase 4 (Categories) done: **D-82** added (`Icon` column + migration `AddCategoryIcon`, the design's 23 icons, list/create/edit/delete, built-ins read-only, case-insensitive duplicate names, type locked and delete blocked while in use). **D-32** rules done; **D-35** partly done; **D-37** category check done; D-56, D-60, D-100 (now 46 tests) and the D-77 icon gap updated. |
| 2026-11-26 | Phase 5 (Transactions) done: **D-83** added (list with filters and pages, add/edit/delete, wallet and category ownership checks on every save, grouped category dropdown, text amount box, empty states, Unicode output). **D-35, D-36, D-39, D-41** done; D-34, D-56, D-60, D-63, D-79 and D-100 (now 74 tests) updated. |
| 2026-11-26 | Home page: logged-in users see **Add transaction** / **Transactions** instead of **Sign up** / **Log in** (D-77 known gap, until the Dashboard in phase 8). `HomeTests` added (D-100, now 76 tests). |
| 2026-11-26 | **D-84** added: our own error page ("Page not found" etc.) via `UseStatusCodePagesWithReExecute` + `HomeController.HttpStatus`, keeping the real status code; the template's `Error.cshtml`/`ErrorViewModel` replaced by `StatusPage.cshtml`/`StatusPageViewModel`; Dashboard highlighted only on the home page. D-62 note and D-100 (now 82 tests) updated. |
| 2026-11-26 | Phase 6 (first report + chart) done: **D-85** added (Reports page with period buttons incl. custom dates, wallet filter, totals, expenses by category with percentages, Chart.js 4.6.1 doughnut, colours validated for colour blindness). D-80 and D-81 partly done (with as-built notes); D-56 and D-100 (now 105 tests) updated. |
| 2026-11-26 | Phase 7 + the chart part of phase 8 done: **D-86** added (income vs. expenses per month as striped/solid grouped bars + table, balance over time as a line + table, 6-month window, one query for the whole page). D-80 and D-81 done; D-85 and D-100 (now 114 tests) updated. |
| 2026-11-26 | **D-86 changed:** the monthly cards start at the month of the first transaction instead of always showing 6 months (a new user saw months of 0 € and an unchanged starting balance as if it were history). Zero is shown without a sign; single-month charts centred; D-100 now 119 tests. |
| 2026-11-26 | Phase 8 done: **D-87** added (the Dashboard as the logged-in home page: total balance, this month's income/expenses/net, expenses doughnut with legend, 5 latest transactions). The row projection moved to `TransactionListItemViewModel.FromTransaction`. D-56, D-77 note and D-100 (now 124 tests) updated. |
| 2026-11-26 | **D-88** added: `Wallet.CreatedAt` (migration `AddWalletCreatedAt`, existing wallets back-filled); the Reports history counts each wallet's starting balance from when it was added and starts when tracking began (replaces D-86's first-transaction rule, and fixes its trade-off). D-30 table and D-100 (now 127 tests) updated. |
| 2026-11-26 | **D-89** added: the Profile page (full name, workplace, preferred bank; email read-only; links to Identity's password/email/data pages). Phase 2 complete. D-56 (all controllers built) and D-100 (now 134 tests) updated. |
| 2026-11-26 | **D-90** added: account pages scaffolded and redesigned (tabs, site layout), email change with password instead of email confirmation, data download incl. wallets/categories/transactions, and account deletion through `UserDataService.DeleteAllAsync` (D-37 done; Microsoft's plain delete failed on the foreign keys). D-74 done, D-100 now 145 tests. |
| 2026-11-26 | **D-47** done: `DemoDataSeeder` (Development only, switched by `DemoData:Enabled`, off in tests): demo login `demo@example.com` / `Demo-pass-123`, 4 wallets, 2 own categories, ~110 transactions over seven months, fixed random seed. D-100 now 149 tests. |
| 2026-11-26 | **D-91** done: Bulgarian translation (one shared `SharedResource.bg.resx`, ~280 texts; EN \| BG switch with a cookie; numbers, dates and amount input in the chosen language; built-in categories and wallet types translated; Identity's and MVC's messages translated; completeness test). **D-52**'s decimal-comma script done. `[Range]` limits parsed culture-independently (crash found in Bulgarian). Starting balance box is now a text box. D-100 now 159 tests. |
