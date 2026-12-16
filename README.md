# Northwind People

A small HR system built with ASP.NET Core Blazor (.NET 10, interactive server rendering), EF Core and SQLite.

## Features

- **Overview**: headcount and hiring numbers, requests waiting on a decision (approve or decline inline), who's out today, headcount by team, upcoming work anniversaries and recent joiners.
- **People**: a searchable, sortable directory you can filter by team or status (current, on leave, former).
- **Profiles**: contact and employment details (salary hidden until you click Show), reporting line, time-off balances, request history. Includes offboarding and reinstating.
- **Add / edit person**: validated form. It blocks duplicate emails and reporting loops.
- **Time off**: a two-week team calendar, plus Needs decision, Upcoming and History lists. A booking drawer shows working days and the remaining balance as you fill it in.
- **Departments**: one card per team with headcount, average tenure, open roles, lead and members. You can create, edit and delete departments.
- **Hiring**: open roles with a stage board (Applied → Screening → Interview → Offer → Hired). You can reject or restore candidates, pause or close a role, and add candidates and roles.

### Leave rules

- Requests are counted in working days (Mon–Fri). A range that only covers a weekend is rejected.
- Annual allowances: 20 vacation days and 10 sick days. Approved and pending requests both count against the allowance. Parental and unpaid leave have no cap.
- A request can't overlap another pending or approved request for the same person.
- Only pending requests can be approved or declined. Pending requests can be cancelled, and so can approved ones that haven't started yet.
- Offboarding someone moves their direct reports to their manager, cancels their pending requests and removes them as a department lead.

## Running

```powershell
dotnet run --project src/HRSystem --launch-profile http
```

Then open http://localhost:5002.

On first run the app creates `src/HRSystem/hr.db` and fills it with a demo organisation: 42 people, 7 departments, leave history and a hiring pipeline. Dates are relative to today, so the demo always looks current. To start again, delete `hr.db` and restart.

## Tests

```powershell
dotnet test
```

The tests cover the leave rules and the employee rules (reporting loops, duplicate emails, offboarding). They run against in-memory SQLite.

## Project layout

```
src/HRSystem
  Domain/        Entities, enums, LeaveCalendar (working days and allowances)
  Data/          HrDbContext, SeedData
  Services/      EmployeeService, LeaveService, DepartmentService, RecruitingService, DashboardService, ToastService
  Components/
    Layout/      App shell and sidebar
    Shared/      Icon, Avatar, Badge, Drawer, ToastHost, EmptyState
    Pages/       Overview, People, Time off, Departments, Hiring
  wwwroot/app.css  The whole design system (no CSS framework)
tests/HRSystem.Tests
```

## Notes

- There's no authentication. The signed-in admin in the sidebar is a placeholder. Add ASP.NET Core Identity or Entra ID before using this with real data.
- The schema is created with `EnsureCreated`. Switch to EF Core migrations once the model needs to change against a database you want to keep.
