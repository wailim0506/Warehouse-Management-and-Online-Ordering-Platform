using LMCIS.controller.Development;
if (args is ["seed-demo"]) {
    try {
        DemoDatabaseSeeder.Initialize(Environment.GetEnvironmentVariable("WAREHOUSE_SEED_CONNECTION_STRING"),
            "warehouse_demo", Environment.GetEnvironmentVariable("WAREHOUSE_DEMO_PASSWORD"));
        Console.WriteLine("Demo schema ready.");
    } catch (Exception ex) {
        Console.Error.WriteLine("Demo initialization failed: " + ex.GetBaseException().GetType().Name + " " + ex.GetBaseException().TargetSite?.Name + " " + (ex.GetBaseException() as MySql.Data.MySqlClient.MySqlException)?.Number);
        Environment.ExitCode = 1;
    }
    return;
}
WarehouseHost.Run();
