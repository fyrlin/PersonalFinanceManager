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
11. [Open decisions](#11-open-decisions)
12. [Glossary](#12-glossary)
13. [Change log](#change-log)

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

**In plain words.** Instead of writing SQL by hand, we write C# classes (like `Account`) and let Entity Framework Core translate between those objects and database tables. Writing `context.Account.Where(a => a.Balance > 0)` in C# becomes a SQL `SELECT ... WHERE` automatically.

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
  - *Alternative used in newer code:* the `required` keyword (`public required string Name { get; set; }`) makes the compiler force every `new Account { ... }` to set `Name`. We may use `required` for new entities. Both styles produce the same database column.

**Trade-offs.** A few more question marks and the occasional `null!`, in exchange for catching a whole class of bugs before running the program.

---

### D-10 · Entity classes: `Account` and `Category` (current form)
**Status:** Done; will be extended in phase 1 (see section 5)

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

---

### D-11 · `AppDbContext`
**Status:** Done; will be extended in phase 1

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
- Rename the sets to plural (`Accounts`, `Categories`, `Transactions`). That's the common .NET convention, and it reads naturally in queries (`context.Transactions.Where(...)`).
- Add an `OnModelCreating` override for configuration that conventions can't express: indexes, delete behaviour and seed data.

---

### D-12 · `Program.cs`: application startup
**Status:** Done; will be extended in phase 1–2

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
**Status:** Planned (packages already added)

**In plain words.** Building a login system yourself is risky: passwords must be stored safely, accounts must be locked after repeated wrong guesses, sessions must be secure. Microsoft provides **ASP.NET Core Identity**, a tested, maintained system that does all of this. We use it rather than writing our own.

**Technical detail.**
- **Packages**
  - `Microsoft.AspNetCore.Identity.EntityFrameworkCore` (Data project) stores users, password hashes, roles, and claims in our database through EF Core.
  - `Microsoft.AspNetCore.Identity.UI` (Web project) provides ready-made Register, Login, Logout, and Manage-account pages as a Razor Class Library. They're served under `/Identity/Account/...`.
- **What Identity gives us**
  - **Password hashing** with PBKDF2 (HMAC-SHA512, 100,000 iterations by default in current versions) and a random salt per user. Passwords are never stored or logged in readable form.
  - **Account lockout** after repeated failed logins.
  - **Authentication cookies** that are encrypted and protected against tampering by the Data Protection API.
  - A **security stamp**, which invalidates existing sessions when the password changes.
  - Password strength rules, configurable in `Program.cs`.
- **Setup in `Program.cs`**
  - `AddDefaultIdentity<ApplicationUser>(...)` + `.AddEntityFrameworkStores<AppDbContext>()`
  - `app.UseAuthentication()` before `UseAuthorization()`
  - `app.MapRazorPages()`, because the Identity UI pages are Razor Pages
- **Email confirmation.** `options.SignIn.RequireConfirmedAccount` will be `false`, since the project has no email-sending service. With it `true`, nobody could finish registering.
- **Navbar.** A `_LoginPartial.cshtml` shows "Register / Login" or "Hello, *name* / Logout".

**Alternatives.**
- *Custom user table + hand-written hashing*: educational, but easy to get dangerously wrong.
- *External login (Google, Microsoft)*: convenient for users, but needs registered API keys. It can be added on top of Identity later.

**Trade-offs.** Identity adds about seven tables (`AspNetUsers`, `AspNetRoles`, `AspNetUserClaims`, etc.), and its pages look generic until customised. To customise a page, it can be **scaffolded**: copied into our project as editable files. We'll do this for the Register page if it needs extra fields (see D-22).

---

### D-21 · `AppDbContext` inherits from `IdentityDbContext<ApplicationUser>`
**Status:** Planned

**In plain words.** Users and finance data live in the same database, so a transaction can point directly at the user who owns it.

**Technical detail.**
- `IdentityDbContext<TUser>` already defines the `DbSet`s and table configuration for Identity.
- Our context inherits it and adds our own sets.
- In `OnModelCreating` we **must call `base.OnModelCreating(builder)` first**. Otherwise Identity's key and index configuration is lost and migrations fail.

**Alternatives.** A separate database for users. It gives better isolation, but you can't have foreign keys between users and their data, and there's twice the configuration.

---

### D-22 · `ApplicationUser` with extra profile fields
**Status:** Planned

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
- FullName will be collected either on a scaffolded Register page or on the Profile page right after registration (see D-71).

**Privacy / data minimisation.** The application is used in the EU, so GDPR's principle of collecting only necessary data applies. We deliberately **do not** store IBANs, card numbers, bank login credentials, or national ID numbers. Workplace and preferred bank are optional and can be left empty.

---

## 5. Database design

### Entity overview (planned)

```
ApplicationUser 1 ──< Account 1 ──< Transaction >── 1 Category
       │                                                │
       └──────────────────< Category (custom) >─────────┘
                    (UserId = null → built-in)
```

---

### D-30 · `Account` (wallet) table
**Status:** Planned (the table exists; fields change). See also open decision D-70.

| Field | Type | Rules |
|---|---|---|
| `Id` | int | primary key |
| `UserId` | string, FK → AspNetUsers | required; the owner |
| `Name` | string | required, max 100 |
| `Description` | string? | max 500 |
| `Type` | enum `AccountType` | Cash / Bank / Savings / Card |
| `InitialBalance` | decimal | the amount on the account when it was added to the app |

**In plain words.** An account is any place money sits: a wallet, a bank account, a savings account, a card. Each belongs to one user.

**Technical detail.** `AccountType` is a C# `enum`. EF stores it as an integer by default, which is compact and fast. It could be stored as text with `.HasConversion<string>()` for readability in database tools; we keep integers unless there's a need.

---

### D-31 · Current balance is calculated, not stored
**Status:** Planned (replaces the stored `Balance` column from the initial migration)

**In plain words.** Instead of saving a "current balance" number and trying to keep it correct every time a transaction is added, edited, or deleted, we store only the **starting balance** and calculate the current balance from the transactions. Then the balance can never be wrong or out of sync: it is always the true sum.

**Technical detail.** `CurrentBalance = InitialBalance + Σ(income transactions) − Σ(expense transactions)`, computed in a query or a service method when displayed.

**Alternatives.** Store `Balance` and update it in every create/edit/delete. That's faster to read, but each of those three operations has to adjust it correctly, including when a transaction moves between accounts or changes category type. A single bug there corrupts balances permanently.

**Trade-offs.** One extra sum per page view. At personal-finance data volumes (thousands of rows) this is negligible. If it ever mattered, a cached balance could be added and verified against the calculated one.

---

### D-32 · `Category` table: built-in and custom categories in one table
**Status:** Planned

| Field | Type | Rules |
|---|---|---|
| `Id` | int | primary key |
| `Name` | string | required, max 50 |
| `Description` | string? | max 200 |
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
**Status:** Planned

**In plain words.** The default categories are part of the database definition itself, so every new database, on any computer, has them automatically.

**Technical detail.**
- In `OnModelCreating`: `modelBuilder.Entity<Category>().HasData(new Category { Id = 1, Name = "Salary", Type = Income }, ...)`.
- EF writes these rows into a migration as `InsertData` calls.
- `HasData` requires **fixed primary key values**, because EF compares them between migrations to detect changes. So built-in IDs are reserved (1–100).
- Seed list:
  - **Income:** Salary, Freelance, Gifts, Other income.
  - **Expense:** Food, Rent, Utilities, Transport, Health, Entertainment, Shopping, Other.

**Alternatives.** Seed at startup in code (check if empty, then insert). That's more flexible, but the data isn't part of the migrations.

---

### D-34 · `Transaction` table
**Status:** Planned

| Field | Type | Rules |
|---|---|---|
| `Id` | int | primary key |
| `AccountId` | int, FK → Account | required |
| `CategoryId` | int, FK → Category | required |
| `Amount` | decimal | required, > 0, max 2 decimal places |
| `Date` | `DateOnly` | required; the day the money moved |
| `Description` | string? | max 200 |
| `CreatedAt` | DateTime (UTC) | set automatically |

**Technical notes.**
- The class is called `Transaction`. `System.Transactions.Transaction` also exists in .NET, but that namespace isn't among the implicit usings, so there's no clash. If one ever appears, the fully qualified name `PersonalFinanceManager.Data.Transaction` resolves it.
- The table will be named `Transactions` (from the `DbSet`). `TRANSACTION` is a SQL keyword, but EF always quotes identifiers, so this is safe either way.
- **Indexes** on `AccountId`, `CategoryId` (created automatically for foreign keys) and on `Date`, since almost every report filters by date range.

---

### D-35 · A transaction's type (income/expense) comes from its category
**Status:** Planned

**In plain words.** We don't ask "is this income or expense?" *and* "which category?" separately, because the answers could contradict each other (an "expense" filed under "Salary"). The category already knows whether it is income or expense, so the transaction simply inherits that.

**Technical detail.**
- `Transaction` has no `Type` column. Queries use `t.Category.Type`.
- The create/edit form groups the category dropdown into Income and Expense sections (`<optgroup>`), so it's still clear to the user.
- **Consequence:** a category's `Type` can't be changed once transactions use it, because that would silently flip them all from income to expense. The edit form disables the field in that case, and the server rejects the change.

**Alternatives.** Store `Type` on both the transaction and the category and validate that they match. That's redundant data, which can end up contradicting itself.

---

### D-36 · Amounts are always positive
**Status:** Planned

**In plain words.** You enter "45.90" for a grocery purchase, not "−45.90". Whether it adds or subtracts is decided by the category type. This avoids confusion about signs and double negatives.

**Technical detail.** `[Range(typeof(decimal), "0.01", "1000000000")]` on the view model, plus a server-side check. Totals compute `income − expense` explicitly.

---

### D-37 · Deleting is blocked while data depends on it (`DeleteBehavior.Restrict`)
**Status:** Planned

**In plain words.** If you try to delete a category or account that still has transactions, the app refuses and explains why, instead of quietly deleting all those transactions along with it.

**Technical detail.**
- EF Core's default for a *required* foreign key is **cascade delete**: deleting the parent deletes all children.
- We override this in `OnModelCreating`: `.OnDelete(DeleteBehavior.Restrict)` on `Transaction → Category` and `Transaction → Account`.
- The controller checks `AnyAsync(t => t.CategoryId == id)` first and shows a friendly message. The database constraint is the safety net.
- SQLite only enforces foreign keys when `PRAGMA foreign_keys = ON`. The EF Core SQLite provider turns this on automatically for every connection it opens.
- **Exception:** deleting a *user* (from Identity's "Delete personal data" page) should remove all their data. The `User → Account` and `User → Category` relations cascade, and the user's transactions are removed first.

---

### D-38 · Text length limits
**Status:** Planned

**In plain words.** Each text field has a maximum length (for example 100 characters for a name), so the pages stay readable and nobody can paste in megabytes of text.

**Technical detail.**
- `[MaxLength(n)]` / `[StringLength(n)]` annotations, or `HasMaxLength(n)` in configuration.
- **Important:** SQLite ignores declared lengths. `TEXT` has no limit, so the database itself won't enforce them.
- The limits are therefore enforced by **model validation** in the application (D-52). On a database server like SQL Server or PostgreSQL, the same configuration would also create `nvarchar(100)` / `varchar(100)` columns.

---

### D-39 · Timestamps in UTC
**Status:** Planned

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
**Status:** Planned

**In plain words.** A transaction happens on a *day*. Storing a full date and time would mean dealing with midnight, time zones, and "is 23:30 yesterday or today?" — so we store just the date.

**Technical detail.**
- `DateOnly` (.NET 6+) is supported by EF Core 8+ on SQLite, stored as `TEXT` in `yyyy-MM-dd` format, which also sorts correctly as text.
- MVC model binding and the input tag helper render it as `<input type="date">`, giving the browser's native date picker.
- Date range filters use inclusive bounds: `t.Date >= from && t.Date <= to`.

---

### D-45 · Migration reset before phase 1
**Status:** Planned

**In plain words.** The current single migration was made before the real design existed. Since there's no real data anywhere yet, the cleanest option is to delete it and create one new "initial" migration that matches the final design, rather than stacking fix-up migrations on top.

**Technical detail.**
- Delete `Migrations/` and any local `finance.db`.
- Run `dotnet ef migrations add InitialCreate ...`.
- This is only acceptable **before** anyone has data worth keeping. From then on, every change is a new migration.

---

### D-46 · Apply migrations automatically at startup in Development
**Status:** Planned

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
**Status:** Planned (phase 8)

**In plain words.** For testing and presenting, the app can fill itself with a demo user and a few months of realistic transactions, so the reports and charts have something to show.

**Technical detail.**
- A `DemoDataSeeder` class runs after `Migrate()` in Development.
- It does nothing if the demo user already exists.
- It creates the user through `UserManager<ApplicationUser>.CreateAsync` (so the password is hashed properly), then adds accounts and transactions.
- The demo credentials are documented in the README.

---

## 6. Web layer: controllers, views, forms

### D-50 · Aggregations are done in memory after filtering
**Status:** Planned

**In plain words.** To calculate report totals, we first ask the database for just the relevant transactions (this user, this period), then add them up in C#.

**Technical detail.**
- Because SQLite stores `decimal` as text (D-40), the EF Core SQLite provider can't translate some decimal operations into SQL (ordering, comparisons, and aggregates in some cases), and throws at runtime when asked to.
- To stay predictable, queries **filter in SQL** (by user, date, account: all integer, date, or text comparisons SQLite handles) and then **aggregate with LINQ to Objects** after `ToListAsync()`.
- A user's transactions over a period number in the hundreds or thousands, so the cost is negligible.

**Alternatives.**
- A different database with native decimal support (PostgreSQL / SQL Server): the sums would run in SQL.
- Storing cents as `long` (D-40).

---

### D-51 · View models instead of binding entities directly
**Status:** Planned

**In plain words.** Forms don't write straight into database objects. Each form has its own small class listing exactly the fields the user is allowed to submit. This stops someone from sneaking extra fields into the request, for example setting `UserId` to another person's ID.

**Technical detail.**
- This prevents **over-posting** (mass assignment). Model binding fills *every* matching property, so binding an entity directly would let a crafted request set `UserId`, `Id`, or `CreatedAt`.
- View models such as `TransactionFormViewModel` contain only `AccountId`, `CategoryId`, `Amount`, `Date`, `Description`, plus the dropdown lists.
- The controller copies the values onto the entity and sets owner fields itself from the logged-in user.
- `[Bind]` attribute whitelisting was considered, but it's easy to forget when a field is added, and it mixes validation concerns into the entity.

---

### D-52 · Validation: data annotations + `ModelState`, client and server
**Status:** Planned

**In plain words.** Every form is checked twice:
- in the browser, for instant feedback ("Amount is required"),
- on the server, which is the check that counts, because browser checks can be bypassed.

**Technical detail.**
- Attributes on view models: `[Required]`, `[StringLength]`, `[Range]`, `[DataType]`, `[Display(Name = ...)]`.
- Controllers check `ModelState.IsValid`. If it's invalid, they redisplay the same view with messages (`asp-validation-for`, `asp-validation-summary`).
- Client-side, `_ValidationScriptsPartial.cshtml` (jQuery Validation + Unobtrusive, already in the template) reads the same rules from `data-val-*` attributes generated by the tag helpers. One definition, two enforcement points.
- Business rules that attributes can't express are added with `ModelState.AddModelError(...)`. Examples: "this category belongs to someone else", "a category with this name already exists".

---

### D-53 · Post/Redirect/Get and confirmation messages
**Status:** Planned

**In plain words.** After you save a form, the app sends you to a new page instead of showing the result directly. That way, refreshing the browser doesn't submit the form a second time and create a duplicate transaction.

**Technical detail.**
- A successful `POST` returns `RedirectToAction(nameof(Index))`.
- The success message ("Transaction saved") is passed through `TempData`, which survives exactly one redirect, and is shown by the layout as a Bootstrap alert.

---

### D-54 · Deleting needs a confirmation page and a POST
**Status:** Planned

**In plain words.** Clicking "Delete" first shows "Are you sure?" with the details. Only the confirm button actually deletes.

**Technical detail.**
- `GET /Transactions/Delete/5` shows the confirmation.
- `POST /Transactions/Delete/5` (action `DeleteConfirmed`, with `[HttpPost, ActionName("Delete")]`) performs it.
- A `GET` request must never change data: browsers, link previews, and crawlers follow `GET` links freely. It also lets anti-forgery protection apply (D-61).

---

### D-55 · Async database calls
**Status:** Planned

**In plain words.** While waiting for the database, the server can serve other requests instead of standing idle.

**Technical detail.** Controller actions are `async Task<IActionResult>` and use `ToListAsync`, `FirstOrDefaultAsync`, `SaveChangesAsync`. Waiting on I/O releases the thread back to the pool.

---

### D-56 · Controllers and site structure
**Status:** Planned

| Controller | Actions | Notes |
|---|---|---|
| `HomeController` | `Index`, `Privacy`, `Error` | `Index` shows a landing page to visitors and the dashboard to logged-in users |
| `ProfileController` | `Index`, `Edit` | Edits `ApplicationUser` fields via `UserManager` |
| `AccountsController` | `Index`, `Create`, `Edit`, `Delete` | Index shows calculated balances (D-31) |
| `CategoriesController` | `Index`, `Create`, `Edit`, `Delete` | Built-ins are read-only |
| `TransactionsController` | `Index` (with filters), `Create`, `Edit`, `Delete` | Filters are query-string parameters, so filtered views can be bookmarked |
| `ReportsController` | `Index` | Period/account filters; totals, tables, charts |

Identity's pages (`/Identity/Account/Register`, `/Login`, `/Logout`, `/Manage`) come from the Identity UI package (D-20).

**Naming note.** `AccountsController` (wallets) and Identity's `/Identity/Account/...` (user login) both use the word "account". They don't conflict technically, because Identity's pages live in a separate *area*. In the UI, wallets are labelled "Accounts" and login-related links say "Login" or "Profile", to keep them clearly apart.

---

## 7. Security

### D-60 · Every query is scoped to the logged-in user
**Status:** Planned

**In plain words.** This is the most important security rule in the app: **a user can only ever see or change their own data.** Every list, every edit, and every delete checks ownership. Typing someone else's transaction number into the address bar shows "Not found".

**Technical detail.**
- The current user's ID is read with `UserManager.GetUserId(User)`, which reads the `NameIdentifier` claim from the authentication cookie.
- Every query includes the ownership condition:
  - `Accounts.Where(a => a.UserId == userId)`
  - `Transactions.Where(t => t.Account.UserId == userId)`
  - Categories: `UserId == userId || UserId == null` for reading, `UserId == userId` for changing.
- Edit/Delete load the record **with** the ownership condition. A record that's missing *or* belongs to someone else both return `NotFound()` (404).
  - We return 404 rather than 403 (Forbidden) so that an attacker can't even learn that record 57 exists.
- On create/edit, the submitted `AccountId` and `CategoryId` are also checked for ownership. Without that, someone could file a transaction into another user's account by editing the form.
- This class of bug is called **IDOR** (Insecure Direct Object Reference). It's one of the most common web vulnerabilities, which is why this rule is applied everywhere and tested deliberately.
- **SQL injection**: not possible through EF Core LINQ queries, because values are always sent as parameters, never pasted into the SQL text.

**Alternatives.** EF Core **global query filters** (`HasQueryFilter(a => a.UserId == _currentUserId)`) apply the condition automatically to every query, so a forgotten `Where` can't leak data. It's more robust, but the logic becomes invisible when reading a controller. We start with explicit filtering for clarity, and may switch to query filters as hardening (see D-72).

---

### D-61 · Anti-forgery protection on all forms
**Status:** Planned

**In plain words.** Another website can't trick your logged-in browser into submitting a form to our app, for example deleting your transactions from a hidden form on a malicious page.

**Technical detail.**
- This defends against **CSRF** (Cross-Site Request Forgery).
- The `<form>` tag helper automatically adds a hidden `__RequestVerificationToken`.
- `AutoValidateAntiforgeryTokenAttribute` is registered as a **global filter** (`AddControllersWithViews(o => o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()))`). Every unsafe method (POST/PUT/DELETE) then requires a valid token, without having to remember `[ValidateAntiForgeryToken]` on each action.
- Identity's authentication cookie is `SameSite=Lax` by default, an additional layer of protection.

---

### D-62 · Login required everywhere except public pages
**Status:** Planned

**Technical detail.**
- `[Authorize]` on every controller except `HomeController`. Its `Index` serves visitors too, and the Identity pages handle their own access.
- Unauthenticated users are redirected to `/Identity/Account/Login?ReturnUrl=...` and sent back after logging in.

**Alternative.** A global *fallback policy* that requires authentication by default, with `[AllowAnonymous]` on public actions: safer by default. We may adopt it alongside D-72.

---

### D-63 · Output encoding (XSS protection)
**Status:** Planned (automatic)

**In plain words.** If someone types `<script>` into a transaction description, it's displayed as text, not run as code.

**Technical detail.**
- Razor HTML-encodes every `@value` by default.
- `Html.Raw` is never used on user input.
- Chart data is passed through `Json.Serialize`, which escapes it safely for embedding in a script (D-81).

---

## 8. Reports and charts

### D-80 · Reports page design
**Status:** Planned

**In plain words.** You choose a period (and optionally one account). The page shows:
- total income, total expenses, and the difference,
- how much went to each category, and what percentage of the total that is,
- a month-by-month summary.

**Technical detail.**
- **Inputs** (query string): `period` (`thisMonth`, `lastMonth`, `thisYear`, `custom`), `from`, `to`, `accountId?`. The predefined periods are converted to `from`/`to` dates on the server.
- **Processing:** one filtered query (D-50), then LINQ `GroupBy` on category and on `(Year, Month)`.
- **Percentages:** `categoryTotal / typeTotal × 100`, rounded to 1 decimal. Division by zero is guarded: no expenses means 0%, not an error.
- **Output:** a `ReportViewModel` containing totals, a list of category rows, a list of month rows, and the chart data (D-81).

---

### D-81 · Chart.js, served locally, data embedded in the page
**Status:** Planned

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

**Future.** Multi-currency would add a `Currency` code to `Account`, plus an exchange-rate source.

---

### D-91 · Languages: English first, Bulgarian added later
**Status:** Planned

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
- **Identity UI pages** are not localized out of the box. They'll need to be scaffolded to translate them (part of phase 8).

**Trade-offs.** Wrapping every string in `Localizer[...]` from the start costs a little effort now, but saves going through every view later.

---

## 10. Scope

### D-95 · Deliberately out of scope (for now)
**Status:** Decided

| Feature | Why not now | How it would fit later |
|---|---|---|
| Budgets per category with over-budget warnings | Not in the core requirements | New `Budget` table (UserId, CategoryId, Limit, From, To); spending calculated like reports |
| Scheduled / recurring payments, "upcoming payments" | Not in the core requirements | New `ScheduledPayment` table; "Mark as paid" creates a transaction |
| Transfers between own accounts | Would distort income/expense statistics unless modelled specially | A `Transfer` record, or two linked transactions excluded from reports |
| Multiple currencies | Needs exchange rates everywhere | `Currency` on `Account` + a rate service |
| Bank synchronisation | Needs bank APIs and a PSD2-licensed aggregator | An import service creating transactions |
| Tax estimates for utilities and rent | Rules vary and change; needs a reliable source | A report on top of existing categories |
| Email notifications | Needs an email-sending service | `IEmailSender` implementation |

---

## 11. Open decisions

### D-70 · Keep separate accounts (wallets), or attach transactions directly to the user?
**Status:** Open (recommended: **keep accounts**)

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
**Status:** Open (recommended: scaffold the Register page)

- **Scaffold the Register page.** FullName is collected at sign-up, so the user is complete immediately. This needs the Identity scaffolder (`dotnet aspnet-codegenerator identity`), and the Register page will need scaffolding anyway for Bulgarian translation (D-91).
- **Collect it on the Profile page after registration.** No scaffolding, but FullName must then be nullable or have a placeholder value until it's filled in.

---

### D-72 · Hardening: global query filters and a fallback authorization policy
**Status:** Open (recommended: adopt after the core features work)

Switching to automatic per-user filtering (D-60) and "login required by default" (D-62) makes forgetting a check impossible. The cost is that the rules become less visible when reading the code. This decision can be made once the controllers exist and their patterns are clear.

---

## 12. Glossary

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

---

## Change log

| Date | Change |
|---|---|
| 2026-10-22 | Document created. Recorded existing foundation (D-01 – D-14), repository clean-up (D-15 – D-17), and the planned design for the core requirements (D-20 – D-95). Open: D-70, D-71, D-72. |
