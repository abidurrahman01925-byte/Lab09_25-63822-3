# ShopEase – Login, Registration, Roles and Security

OOP2 Lab 09 assignment: a C# Windows Forms application with a SQL Server database.

## Features

- Customer and Shop Owner registration with input validation
- Duplicate username and email checks
- Passwords stored as SHA-256 hashes
- Role-based dashboards: Super Admin, Shop Owner, Customer
- Pending and Suspended accounts cannot log in
- Login button disabled after 3 failed attempts
- Super Admin can search, filter by role, approve and suspend users
- Logout returns to a cleared login form
- SQL injection demonstration (unsafe vs. parameterized login)

## OOP Concepts

- **Abstraction:** abstract `User` class
- **Inheritance:** `SuperAdmin`, `ShopOwner` and `Customer` extend `User`
- **Polymorphism:** `CreateDashboard()` opens the correct form for each role

## Technologies

- C# and Windows Forms (.NET 10)
- SQL Server LocalDB
- ADO.NET (`System.Data.SqlClient`)
- Visual Studio

## How to Run

1. Clone this repository and open the solution in Visual Studio.
2. In **SQL Server Object Explorer**, right-click `(localdb)\MSSQLLocalDB` and choose **New Query**.
3. Run the script in `Lab09.sql`.
4. Press **F5**. Visual Studio restores the NuGet package automatically.

## Test Accounts

These are sample accounts for testing only.

| Username | Password | Role |
|----------|----------|------|
| admin | 1234 | Super Admin |
| karim | 1234 | Shop Owner |
| rafi | 1234 | Customer |

## Screenshots

### Login
![Login](screenshots/1-login.jpg)

### Registration
![Registration](screenshots/2-register.jpg)

### Super Admin Dashboard
![Super Admin](screenshots/3-superadmin.jpg)

### Shop Owner Dashboard
![Shop Owner](screenshots/4-shopowner.jpg)

### Customer Dashboard
![Customer](screenshots/5-customer.jpg)

### SQL Injection: Unsafe Login
![Unsafe login](screenshots/6-unsafe-login.jpg)

### SQL Injection: Safe Login Refused
![Safe login](screenshots/7-safe-login.jpg)

## Author

Abidur Rahman Navo  
BSc in CSE, American International University
