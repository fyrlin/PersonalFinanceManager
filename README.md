# Personal Finance Manager

A web application for keeping track of your personal money: what comes in, what goes out, where it goes, and how that changes over time. Think of it as a notes app built specifically for finances — you record your transactions, sort them into categories, and the application turns them into reports and charts.

> **Status:** early development. The database foundation exists; features below are marked with their current status.
> For the reasoning behind every technical choice, see [`docs/TECHNICAL_DECISIONS.md`](docs/TECHNICAL_DECISIONS.md).

---

## Why use it

Most people know roughly how much they earn, but not where it actually goes. Bank statements list payments, but they don't group them in a way that answers everyday questions:

- *How much did I spend on food last month?*
- *Am I spending more this year than last year?*
- *Which of my accounts is actually holding my money?*

Personal Finance Manager answers these by letting you:

- **Own your data** — everything is entered by you and stored in your own account. No bank connection is needed and no banking credentials are ever asked for.
- **Organize it your way** — a set of ready-made categories is included, and you can create your own.
- **See the bigger picture** — reports for any period, with totals, percentages, and charts.
- **Keep several wallets apart** — cash, bank accounts, savings, and cards each show their own balance.

---

## Features

| Feature | What it does | Status |
|---|---|---|
| **Registration & Login** | Create a personal account; all your data is private to you. | Planned |
| **Profile** | Store your name and optional details such as workplace and preferred bank. | Planned |
| **Accounts (wallets)** | Keep separate balances for cash, bank accounts, savings, and cards. | Planned |
| **Transactions** | Add, edit, and delete income and expenses with date, amount, account, category, and description. Filter by period, account, category, and type. | Planned |
| **Categories** | Built-in income and expense categories, plus your own custom ones. | Planned |
| **Reports** | Pick a period and see total income, total expenses, net result, a breakdown per category (with percentages), and a month-by-month summary. | Planned |
| **Charts** | Expenses by category, income vs. expenses per month, and balance over time. | Planned |
| **Dashboard** | After logging in: this month's numbers, total balance, latest transactions, and a quick chart. | Planned |
| **Languages** | English first; Bulgarian to follow. | Planned |

### Built-in categories

- **Income:** Salary, Freelance, Gifts, Other income
- **Expenses:** Food, Rent, Utilities, Transport, Health, Entertainment, Shopping, Other

### Possible future extensions

These are deliberately **not** part of the current scope, but the design leaves room for them:

- Budgets per category with warnings when exceeded
- Scheduled / recurring payments and an "upcoming payments" list
- Transfers between your own accounts
- Multiple currencies
- Automatic import from a bank
- Tax estimates for bills such as utilities and rent

---

## Privacy & security

- Passwords are never stored in readable form — they are hashed by ASP.NET Core Identity.
- Every page only shows data that belongs to the logged-in user.
- The application does **not** store card numbers, IBANs, or banking passwords.
- Only the personal details needed for the application are collected (data minimisation, in line with GDPR).

---

## Technology

| Part | Technology |
|---|---|
| Language & framework | C# / ASP.NET Core MVC on .NET 10 (LTS) |
| Database | SQLite, accessed through Entity Framework Core 10 |
| Authentication | ASP.NET Core Identity |
| UI | Razor views with Bootstrap 5 |
| Charts | Chart.js |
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

# 2. Create / update the local database from the migrations
dotnet ef database update --project PersonalFinanceManager.Data --startup-project PersonalFinanceManager.Web

# 3. Start the web application
dotnet run --project PersonalFinanceManager.Web
```

Then open the URL printed in the terminal (by default `http://localhost:5065` or `https://localhost:7153`).

The database is a single file, `finance.db`, created next to the web project. It is not committed to Git — every developer has their own local copy. Deleting it and running step 2 again gives you a fresh, empty database.

---

## Project structure

```
PersonalFinanceManager/
├── PersonalFinanceManager.sln          Solution file (opens both projects)
├── dotnet-tools.json                   Local .NET tools (dotnet-ef)
├── README.md                           This file
├── docs/
│   └── TECHNICAL_DECISIONS.md          Every technical decision and why it was made
├── PersonalFinanceManager.Data/        Data layer (class library)
│   ├── AppDbContext.cs                 Entry point to the database
│   ├── Account.cs, Category.cs, ...    Entity classes (one per table)
│   └── Migrations/                     Database schema history
└── PersonalFinanceManager.Web/         Web application (ASP.NET Core MVC)
    ├── Program.cs                      Application startup and configuration
    ├── Controllers/                    Handle requests, one per section of the site
    ├── Views/                          Razor pages (HTML) for each controller
    ├── Models/                         View models used by the pages
    └── wwwroot/                        Static files: CSS, JavaScript, libraries
```

---

## Site map

| Page | Address | Who can see it |
|---|---|---|
| Home / Dashboard | `/` | Everyone (dashboard only when logged in) |
| Register, Login, Logout | `/Identity/Account/...` | Everyone |
| Profile | `/Profile` | Logged-in users |
| Accounts | `/Accounts` | Logged-in users |
| Categories | `/Categories` | Logged-in users |
| Transactions | `/Transactions` | Logged-in users |
| Reports & Charts | `/Reports` | Logged-in users |

---

## Roadmap

| # | Phase | Status |
|---|---|---|
| 1 | Data model, Identity setup, database migration | Planned |
| 2 | Registration, login, profile | Planned |
| 3 | Accounts | Planned |
| 4 | Categories | Planned |
| 5 | Transactions | Planned |
| 6 | Reports | Planned |
| 7 | Charts and dashboard | Planned |
| 8 | Demo data, Bulgarian translation, final polish | Planned |
