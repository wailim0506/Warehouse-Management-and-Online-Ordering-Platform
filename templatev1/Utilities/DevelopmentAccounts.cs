using System.Collections.Specialized;
using System;
using System.Collections.Generic;

namespace LMCIS
{
    public sealed class DevelopmentLogin
    {
        public string UserId { get; private set; }
        public string Password { get; private set; }

        internal DevelopmentLogin(string userId, string password)
        {
            UserId = userId;
            Password = password;
        }
    }

    public static class DevelopmentAccounts
    {
        private static readonly HashSet<string> SupportedRoles = new HashSet<string>(StringComparer.Ordinal)
        {
            "Customer",
            "LmCustomer",
            "SalesManager",
            "OrderClerk",
            "Storeman",
            "DepartmentManager",
            "Delivery",
            "GoodsInward"
        };

        public static bool TryGetLogin(NameValueCollection settings, string role, bool enabled,
            out DevelopmentLogin login)
        {
            login = null;
            if (!enabled || settings == null || string.IsNullOrWhiteSpace(role) || !SupportedRoles.Contains(role))
                return false;

            string userId = settings["DemoLogin." + role + ".UserId"];
            string password = settings["DemoLogin." + role + ".Password"];
            if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(password))
                return false;

            login = new DevelopmentLogin(userId.Trim(), password);
            return true;
        }
    }
}
