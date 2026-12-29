using System.Data;
using System.Dynamic;
using LMCIS.controller;

internal record StaffCommand(string Action, string Id, bool? Enable, string Name, string Phone,
    string Address, int? Percentage, int? Range, DateOnly? Date, string Period, int? Danger, int? Reorder);

internal sealed partial class Workspace
{
    private IEnumerable<string> StaffActions()
    {
        if (ui.CanConfirmOrders) yield return "confirm";
        if (ui.ModifyStore()) yield return "prepare";
        if (ui.ViewSupplier()) yield return "supplier";
        if (ui.CanViewStaffOrders) yield return "invoice";
        if (ui.DeliveryStaff) yield return "ship";
        if (ui.UserMgmt()) {
            yield return "staffStatus";
            yield return "customerStatus";
        }
        if (Manager) {
            yield return "listing";
            yield return "discount";
            yield return "assign";
            yield return "report";
        }
        if (Manager || ui.ModifyStore() || ui.GoodsInward) {
            var access = ui.store();
            if (access.group4) yield return "levels";
            if (access.group3) yield return "cancelReorder";
        }
        if (ui.CanViewStaffOrders || ui.DeliveryStaff)
            yield return "detail";
    }

    private IResult Detail(string id, bool invoice)
    {
        DataTable visible;
        var invoices = new viewInvoiceController(db);
        if (Role == "C")
            visible = invoice ? invoices.CustomerInvoices(User) : new orderListController(db).GetOrder(User, "All", "");
        else if (invoice)
            visible = new staffInvoiceListController(db).getData(User, "IN", "All", Manager);
        else if (ui.DeliveryStaff)
        {
            var delivery = new delivermanOrderListController(db);
            visible = delivery.getAllOrder(User, "");
            visible.Merge(delivery.GetAllFinishedOrder(User, ""));
        }
        else visible = new staffOrderListController(db).getOrder(User, "All", "Date", Manager, "", ui.ModifyStore());
        var row = visible.AsEnumerable().SingleOrDefault(r => r.Field<string>("orderID") == id);
        if (row == null) return Results.NotFound();
        var lines = new staffViewOrderController(db).getOrderedSparePart(id, "None")
            .AsEnumerable().Select(r => new { sku = r["partNumber"], quantity = r["quantity"], price = r["orderUnitPrice"] }).ToArray();
        var subtotal = lines.Sum(line => Convert.ToDecimal(line.quantity) * Convert.ToDecimal(line.price));
        var discount = invoices.OrderDiscount(id);
        var total = decimal.Round(subtotal * (1 - discount / 100m), 2, MidpointRounding.AwayFromZero);
        return Results.Ok(new { lines, subtotal, discount, total, invoice = invoice ? row["invoiceNumber"] : null,
            address = ui.DeliveryStaff ? row["shippingAddress"] : null });
    }

    public IResult Staff(StaffCommand c)
    {
        if (!StaffActions().Contains(c.Action)) return Results.StatusCode(403);
        if (c.Action != "report" && !(c.Action == "discount" && c.Id == null) &&
            (string.IsNullOrWhiteSpace(c.Id) || c.Id.Length > 10 || c.Id.Trim() != c.Id))
            return Results.BadRequest();
        var orders = new staffViewOrderController(db);
        var sales = new OnSaleProductController(account, db);
        bool changed;
        switch (c.Action)
        {
            case "invoice":
            case "detail": return Detail(c.Id, c.Action == "invoice");
            case "levels" when Valid(c.Id) && c.Danger.HasValue && c.Reorder.HasValue:
                changed = new stockController(account, db).UpdateLevels(c.Id, c.Reorder.Value, c.Danger.Value);
                break;
            case "cancelReorder": changed = new stockController(account, db).TryCancelReorder(c.Id); break;
            case "confirm": changed = orders.ConfirmPending(c.Id, account.AccountId, Manager); break;
            case "prepare": changed = orders.ReadyToShipANDDeductQty(c.Id); break;
            case "ship": changed = new viewOrderController(db).FinishAssignedDelivery(c.Id, User); break;
            case "assign": changed = new feedbackController(db).AssignToSelf(c.Id, User); break;
            case "customerStatus" or "staffStatus" when c.Enable.HasValue:
                if (c.Action == "staffStatus" && !new UserController(db).GetUserList("Staff").AsEnumerable()
                    .Any(r => r.Field<string>("staffID") == c.Id && c.Id != User)) return Results.StatusCode(403);
                changed = new UserController(db).ChangeStatus(c.Action == "staffStatus" ? "Staff" : "Customer", c.Id, c.Enable.Value);
                break;
            case "listing" when c.Enable.HasValue:
                changed = sales.ChangeListing(c.Id, c.Enable.Value);
                break;
            case "supplier" when c.Name?.Trim().Length is > 0 and <= 50 && c.Phone?.Trim().Length is > 0 and <= 20 &&
                c.Address?.Trim().Length is > 0 and <= 70:
                changed = new stockController(account, db).UpdateSupplierContact(c.Id, c.Name.Trim(), c.Phone.Trim(), c.Address.Trim());
                break;
            case "discount" when c.Percentage is >= 1 and <= 100 && c.Range is >= 1 and <= 999 && c.Date.HasValue:
                dynamic discount = new ExpandoObject();
                discount.discountID = c.Id ?? sales.GetDiscountID();
                discount.percentage = c.Percentage.Value;
                discount.range = c.Range.Value;
                discount.endDate = c.Date.Value.ToDateTime(TimeOnly.MinValue);
                discount.postDate = DateTime.Today;
                if (c.Id != null) {
                    var existing = sales.GetDiscount().AsEnumerable().SingleOrDefault(r => r.Field<string>("discountID") == c.Id);
                    if (existing == null) return Results.NotFound();
                    discount.postDate = existing["postDate"];
                }
                if (discount.endDate < discount.postDate) return Results.BadRequest();
                changed = c.Id == null ? sales.CreateDiscount(discount) : sales.ModifyDiscount(discount);
                break;
            case "report" when c.Date is DateOnly date && date.Year is >= 1000 and < 9999 &&
                c.Period is "daily" or "monthly" or "yearly":
                var start = new DateTime(date.Year, c.Period == "yearly" ? 1 : date.Month, c.Period == "daily" ? date.Day : 1);
                var end = c.Period == "daily" ? start : (c.Period == "monthly" ? start.AddMonths(1) : start.AddYears(1)).AddDays(-1);
                var rows = new OrderAnalysisReportController(db).GenerateReport(c.Period, start, end);
                return Results.Ok(rows.AsEnumerable().Select(r => new { orderID = r["orderID"],
                    orderDate = Convert.ToDateTime(r["orderDate"]).ToString("yyyy-MM-dd"), orderTotal = r["orderTotal"] }).ToArray());
            default: return Results.BadRequest(new { error = "Check the form values and dates." });
        }
        return changed ? Results.Ok() : Results.Conflict(new { error = "Record changed or unavailable. Refresh and check its status." });
    }
}
