using System.Data;
using System.Text.Json;
using System.Text.RegularExpressions;
using LMCIS.controller;
using LMCIS.controller.Utilities;

internal record Change(string Action, string Sku, bool? Value, string Order, string Message, DateOnly? Date, string Address, int? Quantity, string Reorder);

internal sealed partial class Workspace(Database db, AccountController account, UIController ui, string catalog)
{
    private string User => account.GetUid();
    private string Role => ui.PermissionCode;
    private bool Manager => ui.SalesManager;
    private string Image(string sku) => Path.Combine(catalog, "products", sku + ".png");
    private static bool Valid(string sku) => sku != null && Regex.IsMatch(sku, @"\A[A-Za-z0-9_-]{1,6}\z");
    private DataTable Products() => new productListController(db).GetCustomerProducts();
    public IResult Photo(string sku) =>
        Role == "C" && Valid(sku) && File.Exists(Image(sku)) && Products().AsEnumerable().Any(r => (string)r["partNumber"] == sku)
            ? Results.File(Image(sku), "image/png") : Results.NotFound();

    public object Read()
    {
        var tables = new Dictionary<string, object>();
        void Table(string title, DataTable data, params string[] fields) =>
            tables[title] = data.AsEnumerable().Select(r => fields.ToDictionary(f => f, f =>
                r.IsNull(f) ? null : r[f] is DateTime date ? date.ToString("yyyy-MM-dd") : r[f].ToString())).ToArray();
        object[] products = [];
        var stock = new stockController(account, db);
        if (Role == "C")
        {
            var favourites = new favouriteController(db).GetFavourite(User).AsEnumerable()
                .Select(row => row["itemID"].ToString()).ToHashSet();
            products = Products().AsEnumerable().Select(r => {
                var sku = r["partNumber"].ToString();
                return new {
                    sku, name = r["name"].ToString(), category = r["category"].ToString(),
                    unit = "unit", price = 100L * Convert.ToInt64(r["price"]),
                    stock = Math.Min(Convert.ToInt32(r["quantity"]), Convert.ToInt32(r[account.GetIsLm() ? "LM_onSaleQty" : "onSaleQty"])),
                    threshold = 0, favourite = favourites.Contains(r["itemID"].ToString()),
                    photo = Valid(sku) && File.Exists(Image(sku))
                };
            }).ToArray();
            Table("Invoices", new viewInvoiceController(db).CustomerInvoices(User), "invoiceNumber", "orderID", "orderDate", "status");
            Table("Cart", new cartController(db).getCartItem(User), "partNumber", "name", "quantity", "price");
            Table("Orders", new orderListController(db).GetOrder(User, "All", ""), "orderID", "orderDate", "status");
        }
        if (ui.CanViewStaffOrders)
        {
            Table("Orders", new staffOrderListController(db).getOrder(User, "All", "Date", Manager, "", ui.ModifyStore()),
                "orderID", "orderDate", "shippingDate", "status");
            Table("Invoices", new staffInvoiceListController(db).getData(User, "IN", "All", Manager),
                "invoiceNumber", "orderID", "shippingDate", "status");
        }
        if (ui.DeliveryStaff)
        {
            var delivery = new delivermanOrderListController(db);
            Table("Delivery", delivery.getAllOrder(User, ""), "orderID", "shippingDate", "status");
            Table("Shipped", delivery.GetAllFinishedOrder(User, ""), "orderID", "shippingDate", "status");
        }
        if (Manager || ui.ModifyStore() || ui.GoodsInward)
        {
            Table("Stock", stock.GetPart(), "partNumber", "name", "quantity", "dangerLevel", "reorderLevel", "status");
            if (ui.store().group3) Table("Reorders", stock.GetReorder(), "reorderID", "partNumber", "quantity", "status");
        }
        if (ui.ViewSupplier()) Table("Suppliers", stock.GetSupplierList(), "supplierID", "name", "country", "phone", "address", "status");
        if (ui.UserMgmt())
        {
            var directory = new UserController(db);
            Table("Staff", directory.GetUserList("Staff"), "staffID", "Department", "jobTitle", "status");
            Table("Customers", directory.GetUserList("Customer"), "customerID", "createDate", "status");
        }
        if (Manager)
        {
            var sales = new OnSaleProductController(account, db);
            Table("Listings", sales.GetProduct(), "itemID", "type", "price", "onSaleQty", "status");
            Table("Discounts", sales.GetDiscount(), "discountID", "percentage", "discountRange", "postDate", "endDate");
            Table("Feedback", new feedbackController(db).getAllFeedback(true, User), "feedbackID", "orderID", "content", "feedbackDate", "staffID");
            Table("Reports", new OrderAnalysisReportController(db).GenerateReport("yearly", new DateTime(DateTime.Today.Year,1,1), DateTime.Today),
                "orderID", "orderDate", "OrderStatus", "orderTotal");
        }
        var modules = Role == "C" ? new List<string>{"Products", "Favourites"} : new List<string>();
        modules.AddRange(tables.Keys);
        if (Role == "C") modules.Add("Feedback");
        var history = account.GetFullLog().AsEnumerable().Take(10).Select(r => r["loginDate"]).ToArray();
        using var profile = JsonDocument.Parse(File.ReadAllText(Path.Combine(catalog, "brand.json")));
        string ReadField(string name) => profile.RootElement.GetProperty(name).GetString();
        var brand = new { company = ReadField("company"), system = ReadField("system"),
            currency = ReadField("currency"), accent = ReadField("accent") };
        return new { brand, session = new { uid = User, role = Role, actions = StaffActions(), modules, history, canRequest = ui.ModifyStore(), canReceive = ui.GoodsInward }, products, tables };
    }

    public IResult Apply(Change c)
    {
        if (c.Action == "reorder" && ui.ModifyStore() && Valid(c.Sku) && c.Quantity is > 0 and <= 99999)
        {
            var stock = new stockController(account, db);
            if (stock.SearchPart(c.Sku).Rows.Count != 1) return Conflict();
            stock.CreateReorderRequest(c.Sku, c.Quantity.Value);
            return Results.Ok();
        }
        if (c.Action == "receive" && ui.GoodsInward && Valid(c.Sku) && c.Reorder is { Length: 7 })
            return new stockController(account, db).TryReceive(c.Sku, c.Reorder) ? Results.Ok() : Conflict();
        if (Role != "C") return Results.StatusCode(403);
        if (c.Action is "detail" or "invoice" or "confirmInvoice")
        {
            if (string.IsNullOrWhiteSpace(c.Order) || c.Order.Length > 10) return Results.BadRequest();
            if (c.Action == "confirmInvoice")
                return new viewInvoiceController(db).ConfirmInvoice(c.Order, User) ? Results.Ok() : Results.Conflict(new { error = "Invoice unavailable or already processed. Refresh to check its status." });
            return Detail(c.Order, c.Action == "invoice");
        }
        var cart = new cartController(db);
        var fav = new favouriteController(db);
        if (c.Action == "feedback" && !string.IsNullOrWhiteSpace(c.Message) && c.Message.Length <= 500 &&
            new feedbackController(db).AddFeedback(User, c.Message.Trim(), c.Order)) return Results.Ok();
        if (c.Action == "favourite" && Valid(c.Sku) && c.Value is bool value &&
            Products().AsEnumerable().Any(r => (string)r["partNumber"] == c.Sku) &&
            (value ? fav.AddToFavourite(c.Sku, User) : fav.RemoveFromFavourite(c.Sku, User))) return Results.Ok();
        if (c.Action == "checkout" && c.Date is DateOnly date && date > DateOnly.FromDateTime(DateTime.Today) &&
            !string.IsNullOrWhiteSpace(c.Address) && c.Address.Length <= 80)
            return cart.Checkout(User, date.ToString("yyyy-MM-dd"), c.Address.Trim()) ? Results.Ok() : Conflict();
        if (Valid(c.Sku) && c.Action is "add" or "remove")
            return (c.Action == "add" ? new viewSparePartController(db).AddToCart(User, c.Sku, 1, account.GetIsLm())
                : cart.RemoveReservation(User, c.Sku, account.GetIsLm())) ? Results.Ok() : Conflict();
        return Results.BadRequest(new { error = "Check the selected item, order and form details." });
    }
    private static IResult Conflict() => Results.Conflict(new { error = "Cart changed or inventory unavailable. Refresh and retry." });
}
