# Legend Motor Company Integrated System

![Version](https://img.shields.io/badge/version-1.0.0-blue)
![License](https://img.shields.io/badge/license-MIT-green)

## Table of Contents

- [Legend Motor Company Integrated System](#legend-motor-company-integrated-system)
  - [Table of Contents](#table-of-contents)
  - [Overview](#overview)
  - [Features](#features)
    - [Order Management](#order-management)
    - [Spare Part Management](#spare-part-management)
    - [Stock Management](#stock-management)
    - [User Management](#user-management)
    - [Invoice Management](#invoice-management)
  - [System Requirements](#system-requirements)
    - [Hardware Requirements](#hardware-requirements)
    - [Software Requirements](#software-requirements)
  - [Installation](#installation)
  - [Documentation](#documentation)
  - [Architecture](#architecture)
  - [Database Schema](#database-schema)
  - [Security](#security)
  - [License](#license)
  - [Acknowledgments](#acknowledgments)

## Overview

The Legend Motor Company Integrated System is a comprehensive software application designed to streamline the operations of Legend Motor Company. This centralized platform manages various business aspects including order processing, inventory control, customer management, and financial transactions.

The system includes modules for:
- Order Management
- Spare Part Management
- Stock Management
- User Management
- Invoice Management

## Features

### Order Management
- Process and track customer orders
- Manage order status (Pending, Processing, Ready to Ship, Shipped)
- Generate order serial numbers
- Associate orders with staff accounts for accountability
- Support for delivery relay options

### Spare Part Management
- Track part details including name, quantity, supplier, and category
- Monitor reorder and danger levels for inventory control
- Process reorder requests
- Track part modifications with staff accountability

### Stock Management
- Monitor on-sale quantities for both regular and LM customers
- Track product details including price, description, and category
- Enable/disable products as needed
- Track product modification history

### User Management
- Secure account management for both staff and customers
- Role-based permissions system
- Track login history for security auditing
- Support customer profiles including shipping/billing information

### Invoice Management
- Generate invoices linked to orders
- Track invoice status
- Process payments

### Developer diagnostics
- Configure quick role shortcuts from the login screen by choosing a role marked “(set up)”; shortcuts continue through normal authentication
- Use developer tools when `DevMode` is enabled to check the database with `SELECT 1`, inspect recent logs, filter log entries, and control the console
- Store shortcut credentials per Windows user with DPAPI protection

## System Requirements

### Hardware Requirements
- Processor: 2.0 GHz or faster
- RAM: 4GB minimum (8GB recommended)
- Disk Space: 1GB minimum for application plus database storage

### Software Requirements
- Windows 10 or later
- .NET Framework 4.7.2 or later
- MySQL 5.7 or later / MariaDB 10.4 or later
- Google Maps Static API key (for location features)

## Installation

The setup process involves:

1. **Configuring Application Settings**
   - Follow [Local configuration](docs/configuration.md) to set your own database connection string
   - Configure system parameters

2. **Obtaining a Google Maps Static API Key**
   - Register for a Google Cloud account
   - Enable the Google Maps Static API
   - Generate and configure your API key

3. **Database Setup (Docker - Active Path)**
   - Install Docker Desktop
   - Copy `docker/.env.example` to `docker/.env` and choose a database password, then run:
     `docker compose --env-file docker/.env -f docker/Docker-compose.yml up --build`
   - The database will be automatically set up with the required schema

4. **Running the Application**
   - Launch the WinForms application
   - Log in with an account configured for your database

For local setup, follow the Docker-first steps above.

## Documentation

For detailed setup and workflow documentation, use the Docker wiki as the active docs site:

- Wiki home and commands: [docker/wiki/README.md](docker/wiki/README.md)
- Installation roadmap content: `docker/wiki/src/content/docs/installation/**`
- User workflow content: `docker/wiki/src/content/docs/user-guide/**`

For local developer shortcuts, diagnostics, console, and logging settings, see [Local configuration](docs/configuration.md).

For a separate database with synthetic accounts, products, orders, and stock, see [Demo data](docs/demo-data.md). Preview its contents with `./scripts/seed-demo.ps1 -Preview`; initialization is explicit and preserves an already initialized demo database.

## Testing

On Windows, run the native validation script from PowerShell to restore NuGet packages, build the full solution with Visual Studio MSBuild, run every xUnit test, and save a TRX result:

See [Testing](docs/testing.md) for native test commands and the optional isolated database integration tests.

```powershell
.\scripts\test.ps1 -Configuration Release
```

The native workflow requires Visual Studio or Build Tools with MSBuild, the .NET Framework 4.7.2 targeting pack, and VSTest. MSBuild restores the legacy NuGet packages as part of the workflow. It reports restore, build, test, and zero-test discovery failures as errors.

## Parallels VM Build Workflow

Use this reusable host-side script when you need repeatable validation inside a Windows Parallels VM:

`scripts/parallels-vm-build-check.sh --vm-id <vm-uuid> --repo-path /Users/mythic3014/project/Warehouse-Management-and-Online-Ordering-Platform`

What it does:
- Ensures the VM is running
- Ensures the repo is shared into the VM
- Resolves the guest repo path from `\\Mac\project\...`
- Restores NuGet packages
- Builds `templatev1/lib/controller/controller/controller.csproj`
- Optionally builds `TestController/TestController.csproj`

Useful flags:
- `--skip-test-build` (controller-only verification)
- `--skip-share` (reuse existing VM share)
- `--log-file /path/to/log.txt` (save full execution log)

## Architecture

The system is built using a multi-tier architecture:

- **Presentation Layer**: WinForms application providing the user interface
- **Business Logic Layer**: .NET-based controllers handling business rules
- **Data Access Layer**: Database interaction components
- **Database**: MySQL/MariaDB relational database

## Database Schema

The system utilizes a comprehensive relational database with multiple interconnected tables:

- **Customer Management**: customer, customer_account, customer_login_history
- **Staff Management**: staff, staff_account, staff_login_history, department, jobtitle
- **Inventory Management**: spare_part, product, category, supplier
- **Order Processing**: order_, order_line, shipping_detail, deliveryrelay
- **Financial Records**: invoice, discount

## Security

The system implements multiple security measures:

- Password hashing using bcrypt
- Role-based access control
- Login history tracking
- Account status management


## License

This project is licensed under the MIT License - see the LICENSE file for details.

## Acknowledgments

- ITP4915M Software Engineering course
- SE1D Group 4 development team
- Mock data providers and testers
