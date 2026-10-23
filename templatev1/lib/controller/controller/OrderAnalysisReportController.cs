using System;
using System.Collections.Generic;
using System.Data;
using LMCIS.controller.Utilities;

namespace LMCIS.controller
{
    public class OrderAnalysisReportController : abstractController
    {
        private readonly IDatabase _database;

        public OrderAnalysisReportController(IDatabase database = null)
        {
            _database = database ?? new Database();
        }

        public (string MimeType, string Encoding, string Extension) GetFormatDetails(string reportFormat)
        {
            return reportFormat == "pdf" ? ("application/pdf", "PDF", ".pdf") :
                reportFormat == "excel" ? ("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "EXCELOPENXML", ".xlsx") :
                reportFormat == "word" ? ("application/vnd.openxmlformats-officedocument.wordprocessingml.document", "WORDOPENXML", ".docx") :
                throw new ArgumentException("Invalid report format specified. Please use 'pdf', 'excel', or 'word'.")
                {
                    Source = "OrderAnalysisReportController",
                };
        }

        public DataTable GenerateReport(string period, DateTime startDate, DateTime endDate)
        {
            var query =
                "SELECT orderID, CustomerAccountID, CustomerID, CustomerName, orderDate, OrderStatus, orderTotal " +
                "FROM shippedordertotals WHERE orderDate BETWEEN @StartDate AND @EndDate AND " +
                GetPeriodCondition(period);
            var parameters = new Dictionary<string, object> { { "@StartDate", startDate }, { "@EndDate", endDate } };
            AddPeriodParameters(parameters, period, startDate);
            return _database.ExecuteDataTable(query, parameters);
        }

        private string GetPeriodCondition(string period)
        {
            return period.ToLower() == "yearly" ? "YEAR(OrderDate) = @Year" :
                period.ToLower() == "monthly" ? "MONTH(OrderDate) = @Month AND YEAR(OrderDate) = @Year" :
                period.ToLower() == "daily" ? "CAST(OrderDate AS DATE) = @Date" :
                throw new ArgumentException("Invalid period specified. Please use 'yearly', 'monthly', or 'daily'.");
        }

        private void AddPeriodParameters(Dictionary<string, object> parameters, string period, DateTime startDate)
        {
            switch (period.ToLower())
            {
                case "yearly":
                    parameters.Add("@Year", startDate.Year);
                    break;
                case "monthly":
                    parameters.Add("@Month", startDate.Month);
                    parameters.Add("@Year", startDate.Year);
                    break;
                case "daily":
                    parameters.Add("@Date", startDate.Date);
                    break;
                default:
                    throw new ArgumentException(
                        "Invalid period specified. Please use 'yearly', 'monthly', or 'daily'.");
            }
        }

        public DataTable GenerateItemReport(string period, DateTime startDate, DateTime endDate)
        {
            var query =
                "SELECT * FROM orderitemanalysis WHERE OrderDate BETWEEN @StartDate AND @EndDate AND " +
                GetPeriodCondition(period);
            var parameters = new Dictionary<string, object> { { "@StartDate", startDate }, { "@EndDate", endDate } };
            AddPeriodParameters(parameters, period, startDate);
            return _database.ExecuteDataTable(query, parameters);
        }
    }
}
