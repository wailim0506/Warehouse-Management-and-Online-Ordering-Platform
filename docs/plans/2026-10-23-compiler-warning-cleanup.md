# Compiler Warning Cleanup Implementation Plan

> Execute in this session with the user-requested Luna agents. Root owns builds, verification, and local integration.

**Goal:** Resolve the compiler warnings in the attached build output without suppressing diagnostics or changing warehouse workflows.

**Architecture:** Keep the WinForms/.NET Framework application and existing database adapter. Remove redundant state and dead statements, use the inherited database field consistently, retain public asynchronous contracts, and use explicit PDF point units.

**Tech Stack:** C# / .NET Framework 4.7.2, WinForms, PDFsharp, xUnit, MariaDB in WSL Docker.

## 1. Establish evidence and ownership

- Build and run `scripts/test.ps1 -Configuration Debug` from the isolated `warning-cleanup` worktree at `aac8dd8`.
- Record all unique warnings from the fresh build; the attachment contains 104 warning sites across ten C# diagnostics.
- Use the `warehouse-warning-cleanup` codebase-memory project for structural searches, check path coverage, and read source for the reported metadata changes and partial parse at `staffEditOrder.cs:155`. No `.codegraph` directory exists, so do not create one.

## 2. Controller cleanup (controller worker)

- Own `templatev1/lib/controller/controller/**/*.cs` warning sites, excluding root-owned test/build files.
- Remove redundant hidden `_db` fields after checking constructors and base-field references. Remove genuinely unused fields and exception variables without changing query or error behavior.
- Inspect `viewOrderController.AddBackToSparePartQty`; preserve its `Task<bool>` call contract and exception behavior while removing the misleading async-without-await implementation.
- Report any behavior change needing a regression test before implementing it. Existing controller/inventory tests remain the primary behavior check.

## 3. Catalog and remaining forms (forms worker)

- Own warning sites under `Online_Ordering_Platform`, `Profile`, `System_page`, `On-Sale_Product_Manag`, and `User_Manag`.
- Remove duplicate imports and unused private fields/locals after tracing references; preserve any side effects in initializers.
- Remove unreachable fallback statements in `sparePartList.getViewIndex/getAddCartIndex` after inspecting the live paths.
- Remove unused designer declarations only when neither initialization nor resource references use them. Preserve form/image ownership.

## 4. Order forms and PDF exports (orders worker)

- Own `templatev1/Order_Management/**/*.cs` warning sites, including the unused designer declaration in `CustomerViewOrderDelivery.Designer.cs`.
- Replace obsolete PDFsharp page-width/page-height conversions with `.Point` to preserve point-based bitmap placement.
- Remove unused state/imports/exception variables after source verification. Inspect never-assigned report date fields; preserve generated report behavior and report any actual defect before changing it.
- Regress report defects uncovered by the warnings: export the preview snapshot without re-querying unassigned dates, select the seven fields required by the RDLC, and render Excel/Word in the Open XML formats indicated by their filenames. Remove the unused duplicate export helper after confirming it has no callers.

## 5. Review, verification, and local delivery (root)

- Inspect all agent diffs and independently review lifetime, async, catalog indexing, report periods, and PDF dimensions.
- Correct the existing xUnit assertion-order warning in `TestController/Test.cs`.
- Rebuild Debug and Release, treating compiler warnings as errors, and run the full tests with `WAREHOUSE_TEST_CONNECTION_STRING` against the existing WSL database. Do not restart the running database or app.
- Add focused regression tests only for behavior fixes; observe RED before implementing those fixes.
- Update testing notes with actual warning and test counts. Commit after verification, fast-forward the clean local `feature/sql-hardening-vm-workflow` branch, and keep all commits local per the user's instruction.
