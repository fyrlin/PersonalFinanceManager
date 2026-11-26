# Personal Finance Manager

A web application for keeping track of your personal money: what comes in, what goes out, where it goes, and how that changes over time. Think of it as a notes app built specifically for finances — you record your transactions, sort them into categories, and the application turns them into reports and charts.

> **Status:** early development. Everything planned works, in English and Bulgarian, with the final design: registration and login, the dashboard, wallets, categories, transactions, reports with charts, the profile and account pages, and demo data. Automated tests check it all. Each feature below is marked with its current status.
> For the reasoning behind every technical choice, see [`docs/TECHNICAL_DECISIONS.md`](docs/TECHNICAL_DECISIONS.md).

---

## Why use it

Most people know roughly how much they earn, but not where it actually goes. Bank statements list payments, but they don't group them in a way that answers everyday questions:

- *How much did I spend on food last month?*
- *Am I spending more this year than last year?*
- *Which of my wallets is actually holding my money?*

Personal Finance Manager answers these by letting you:

- **Own your data** — everything is entered by you and stored in your own account. No bank connection is needed and no banking credentials are ever asked for.
- **Organize it your way** — a set of ready-made categories is included, and you can create your own.
- **See the bigger picture** — reports for any period, with totals, percentages, and charts.
- **Keep several wallets apart** — cash, bank accounts, savings, and cards each show their own balance.

---

## Features

| Feature | What it does | Status |
|---|---|---|
| **Registration & Login** | Create a personal account; all your data is private to you. A "Cash" wallet is created for you automatically. | Done |
| **Profile** | Change your name and optional details such as workplace and preferred bank, and reach the password, email and personal-data pages. | Done |
| **Wallets** | Keep separate balances for each place your money sits: cash, bank accounts, savings, and cards. Each shows its current balance, plus a total across all wallets. A wallet that still has transactions can't be deleted. | Done |
| **Transactions** | Add, edit, and delete income and expenses with date, amount, wallet, category, and description. Filter by period, wallet, category, and type; 20 per page, newest first. | Done |
| **Categories** | Built-in income and expense categories (read-only), plus your own custom ones, each with an icon. A category in use can't be deleted or switch between income and expense. | Done |
| **Reports** | Pick a period (this month, last month, this year, or any two dates) and a wallet, and see total income, total expenses, net result, a breakdown per category with percentages, a month-by-month summary, and the balance at the end of each month. | Done |
| **Charts** | Expenses by category (doughnut), income vs. expenses per month (bars), and balance over time (line). Every chart has a table with the same numbers next to it, and the colours stay distinguishable for colour-blind users. | Done |
| **Dashboard** | After logging in: total balance, this month's income, expenses and net, an expenses chart, and the 5 latest transactions. | Done |
| **Languages** | English and Bulgarian: switch with **EN \| BG** in the top bar. Numbers, dates and amounts follow the language (1 234,56 € in Bulgarian). | Done |

### Built-in categories

- **Income:** Salary, Freelance, Gifts, Other income
- **Expenses:** Food, Rent, Utilities, Transport, Health, Entertainment, Shopping, Other

### Possible future extensions

These are deliberately **not** part of the current scope, but the design leaves room for them:

- Budgets per category with warnings when exceeded
- Scheduled / recurring payments and an "upcoming payments" list
- Transfers between your own wallets
- Multiple currencies
- Automatic import from a bank
- Tax estimates for bills such as utilities and rent

---

## Privacy & security

- Passwords are never stored in readable form — they are hashed by ASP.NET Core Identity.
- Passwords need at least 8 characters, with an uppercase letter, a lowercase letter, a digit and a symbol.
- After 5 wrong passwords in a row, the account is locked for 5 minutes.
- Every page only shows data that belongs to the logged-in user.
- The application does **not** store card numbers, IBANs, or banking passwords.
- You can download everything you've entered (Profile → Download or delete your data), and deleting your account removes all of it.
- Changing your password or email, or deleting your account, asks for your current password again.
- Only the personal details needed for the application are collected (data minimisation, in line with GDPR).

---

## Technology

| Part | Technology |
|---|---|
| Language & framework | C# / ASP.NET Core MVC on .NET 10 (LTS) |
| Database | SQLite, accessed through Entity Framework Core 10 |
| Authentication | ASP.NET Core Identity |
| UI | Razor views with the project's own CSS (from the design), Inter font (self-hosted) |
| Charts | Chart.js 4.6.1, served from the project itself (no internet needed) |
| Tests | xUnit, with the app run in memory via `WebApplicationFactory` and an in-memory SQLite database |
| Languages | English and Bulgarian, through ASP.NET Core localization (one translation file) |
| Currency | Euro (EUR) |

---

## Getting started

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- Any IDE (JetBrains Rider, Visual Studio, VS Code) or just a terminal

### Run it

```bash
# 1. Restore the project's local tools (installs the EF Core CLI, dotnet-ef)
dotnet tool restore

# 2. Start the web application
dotnet run --project PersonalFinanceManager.Web
```

Then open the URL printed in the terminal (by default `http://localhost:5065` or `https://localhost:7153`).

### Demo login

When the app runs in Development (the default with `dotnet run` and in Rider), it creates a demo user with about seven months of realistic data, so the Dashboard, reports and charts have something to show:

| Email | Password |
|---|---|
| `demo@example.com` | `Demo-pass-123` |

This happens once, on a database that doesn't have the demo user yet. To get a fresh demo, delete `finance.db` and start the app again. To turn it off, set `"DemoData": { "Enabled": false }` in `PersonalFinanceManager.Web/appsettings.Development.json`.

The database is a single file, `finance.db`, created next to the web project. In Development the app creates it and applies any new migrations automatically when it starts, so there's no separate database command. It is not committed to Git — every developer has their own local copy. Deleting it and starting the app again gives you a fresh database (with the 12 built-in categories and the demo user).

To update the database by hand instead (for example, outside Development):

```bash
dotnet ef database update --project PersonalFinanceManager.Data --startup-project PersonalFinanceManager.Web
```

### Run the tests

```bash
dotnet test
```

The tests start the application in memory with a temporary database, so they never touch your `finance.db`. They use the app the way a browser does (sign up, fill in forms, open pages) and check the results, most importantly that one user can never see or change another user's data. In Rider, the same tests can be run from the **Unit Tests** window.

---

## Project structure

```
PersonalFinanceManager/
├── PersonalFinanceManager.sln          Solution file (opens all three projects)
├── dotnet-tools.json                   Local .NET tools (dotnet-ef, dotnet-aspnet-codegenerator)
├── README.md                           This file
├── docs/
│   └── TECHNICAL_DECISIONS.md          Every technical decision and why it was made
├── PersonalFinanceManager.Data/        Data layer (class library)
│   ├── AppDbContext.cs                 Entry point to the database
│   ├── Wallet.cs, Category.cs, ...     Entity classes (one per table)
│   └── Migrations/                     Database schema history
├── PersonalFinanceManager.Web/         Web application (ASP.NET Core MVC)
│   ├── Program.cs                      Application startup and configuration
│   ├── Controllers/                    Handle requests, one per section of the site (+ LanguageController: EN | BG)
│   ├── Views/                          Razor pages (HTML) for each controller
│   │   ├── Home/                       Landing page (visitors) and Dashboard (logged-in users)
│   │   ├── Profile/                    The Profile page
│   │   ├── Wallets/                    List, New, Edit, Delete (+ _WalletForm, shared by New and Edit)
│   │   ├── Categories/                 List, New, Edit, Delete (+ _CategoryForm with the icon picker)
│   │   ├── Transactions/               List with filters, Add, Edit, Delete (+ _TransactionForm)
│   │   ├── Reports/                    The Reports page (totals, expenses by category, income vs. expenses, balance over time)
│   │   └── Shared/                     Layout (navbar, footer) and shared pieces
│   ├── Areas/Identity/Pages/Account/   Our copies of Identity's pages: Log in, Sign up, Log out, Locked out,
│   │                                   and Manage/ (password, email, personal data, delete account)
│   ├── Models/                         View models used by the pages
│   ├── Resources/                      Translations: SharedResource.bg.resx (Bulgarian)
│   ├── SharedResource.cs               Names the translation file
│   ├── Services/                       Logic that doesn't depend on a page (BalanceCalculator, ReportCalculator, ReportPeriod,
│   │                                   UserDataService: delete or export a user's data, DemoDataSeeder)
│   └── wwwroot/                        Static files, served as-is to the browser
│       ├── css/site.css                The design's styles
│       ├── js/site.js                  Navbar behaviour (menus, mobile burger), filters that apply on change
│       ├── js/reports.js               Draws the charts (Reports page and Dashboard) with Chart.js
│       ├── js/validation-culture.js    Lets form checks accept a decimal comma in Bulgarian
│       ├── fonts/                      Inter font + its licence
│       ├── images/icons/               The design's 23 icons (SVG): features, wallet types, categories
│       └── lib/                        Third-party libraries (Chart.js, jQuery, validation, Bootstrap — unused)
└── PersonalFinanceManager.Tests/       Automated tests (xUnit)
    ├── TestAppFactory.cs               Starts the app in memory with an in-memory database
    ├── TestClients.cs                  Browser-like helpers: sign up, submit forms
    ├── HomeTests.cs                    Landing page for visitors, Dashboard for users
    ├── StatusPageTests.cs              Our "Page not found" page and its status codes
    ├── ProfileTests.cs                 The Profile page: own details only, email can't be changed
    ├── AccountTests.cs                 Password, email, data download, account deletion
    ├── DemoDataTests.cs                The demo user and sample data
    ├── TranslationTests.cs             Every text has a Bulgarian translation; Bulgarian pages work
    ├── ReportsTests.cs                 The Reports page: totals, filters, privacy, safe chart data
    ├── ReportCalculatorTests.cs        Report arithmetic: totals, percentages, chart slices
    ├── ReportPeriodTests.cs            Period buttons → dates (month ends, New Year, leap years)
    ├── WalletsTests.cs                 Wallet pages, incl. "other users can't see or change it"
    ├── CategoriesTests.cs              Category pages, incl. built-ins read-only and the in-use rules
    ├── TransactionsTests.cs            Transaction pages, filters, paging, and the ownership checks
    └── BalanceCalculatorTests.cs       The balance formula on its own
```

---

## Site map

| Page | Address | Who can see it |
|---|---|---|
| Home / Dashboard | `/` | Everyone: visitors see the landing page, logged-in users their Dashboard |
| Sign up, Log in, Log out | `/Identity/Account/Register`, `/Login`, `/Logout` | Everyone |
| Manage account (email, password) | `/Identity/Account/Manage` | Logged-in users (Microsoft's default design for now) |
| Privacy | `/Home/Privacy` | Everyone (placeholder text; not linked from the menu yet) |
| Error pages | any address that doesn't exist, e.g. "Page not found" | Everyone (logged-out visitors are asked to log in first) |
| Profile | `/Profile` | Logged-in users |
| Wallets | `/Wallets` | Logged-in users |
| Categories | `/Categories` | Logged-in users |
| Transactions | `/Transactions` | Logged-in users |
| Reports & Charts | `/Reports` | Logged-in users |

---

## Roadmap

| # | Phase | Status |
|---|---|---|
| 1 | Data model, Identity setup, database migration, test project | Done |
| 2 | Registration (with a default "Cash" wallet), login, profile | Done (the Profile page came last, after phase 8) |
| 3 | Wallets | Done: list with balances and total, create, edit, delete (blocked while transactions exist), the design's Accounts board, 20 automated tests |
| 4 | Categories | Done: built-in + own categories with icons, create, edit (type locked while in use), delete (blocked while in use), the design's Categories board, 26 automated tests |
| 5 | Transactions | Done: list with filters (period, wallet, category, type) and pages, add, edit, delete, the design's Transactions, empty-state, Add and Delete boards, 28 automated tests |
| 6 | First report and first chart: period totals, a per-category table, and the expenses doughnut | Done: also all four periods (incl. custom dates), the wallet filter and percentages, which were planned for phase 7; 23 automated tests |
| 7 | Full reports: ~~all periods and filters, percentages~~ (done in phase 6), monthly summary | Done: income vs. expenses per month (bars + table) |
| 8 | All charts and the dashboard | Done: balance over time (line + table) and the Dashboard |
| 9 | Demo data, Bulgarian translation, custom design for the remaining account pages (Manage account etc.; Log in and Sign up are already done), removal of the development-only scaffolding packages, final polish | Mostly done: wallets remember when they were added (better balance history), Profile page, account pages redesigned (with working account deletion and data download), demo data, Bulgarian translation. Left: removing the development-only scaffolding package |

Every phase adds automated tests for what it builds, most importantly checks that no user can see or change another user's data.

Phase 6 comes straight after transactions on purpose. Reports and charts are core requirements, so a simple working version of both exists early, and phases 7–8 improve on it.
