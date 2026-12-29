using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using LMCIS.controller.Utilities;

namespace LMCIS.controller
{
    public class feedbackController : IDisposable
    {
        private readonly IDatabase _db;
        private readonly bool _ownsDatabase;
        private bool _disposed;

        public feedbackController(IDatabase database = null)
        {
            _ownsDatabase = database == null;
            _db = database ?? new Database();
        }

        internal feedbackController(Func<IDatabase> databaseFactory)
        {
            if (databaseFactory == null) throw new ArgumentNullException(nameof(databaseFactory));
            _db = databaseFactory() ?? throw new InvalidOperationException("The database factory returned null.");
            _ownsDatabase = true;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (_ownsDatabase) _db.Dispose();
        }

        public int CountFeedback()
        {
            string sqlCmd = "SELECT COUNT(*) FROM feedback";
            return Convert.ToInt32(_db.ExecuteDataTable(sqlCmd).Rows[0][0], CultureInfo.InvariantCulture);
        }

        public Boolean AddFeedback(string custID, string feedback, string orderID)
        {
            if (string.IsNullOrWhiteSpace(custID) || string.IsNullOrWhiteSpace(feedback) ||
                string.IsNullOrWhiteSpace(orderID))
            {
                return false;
            }

            if (!string.Equals(orderID, "N/A", StringComparison.Ordinal) &&
                !getOrderID(custID).Contains(orderID))
            {
                return false;
            }

            string feedbackID = FeedBackIdGenerator();
            string customerID = custID;
            string content = feedback;
            DateTime feedbackDate = DateTime.Today;

            string sqlCmd = orderID != "N/A"
                ? "INSERT INTO feedback (feedbackID, customerID, orderID, content, feedbackDate) VALUES (@feedbackID, @customerID, @orderID, @content, @feedbackDate)"
                : "INSERT INTO feedback (feedbackID, customerID, content, feedbackDate) VALUES (@feedbackID, @customerID, @content, @feedbackDate)";

            var parameters = new Dictionary<string, object>
            {
                { "@feedbackID", feedbackID },
                { "@customerID", customerID },
                { "@content", content },
                { "@feedbackDate", feedbackDate }
            };

            if (orderID != "N/A")
            {
                parameters.Add("@orderID", orderID);
            }

            try
            {
                _db.ExecuteNonQueryCommand(sqlCmd, parameters);
            }
            catch (Exception ex)
            {
                throw new Exception("Failed to add feedback", ex);
            }

            return true;
        }

        public string FeedBackIdGenerator()
        {
            string year = DateTime.Now.ToString("yy", CultureInfo.InvariantCulture);
            string prefix = "FB" + year;
            int highestSequence = HighestFeedbackSequence(prefix);
            if (highestSequence >= 999)
            {
                throw new InvalidOperationException("The feedback ID range for this year is exhausted.");
            }

            return prefix + (highestSequence + 1).ToString("D3", CultureInfo.InvariantCulture);
        }

        private int HighestFeedbackSequence(string feedbackPrefix)
        {
            string sqlCmd = "SELECT feedbackID FROM feedback WHERE feedbackID LIKE @feedbackPrefix";
            var feedbackIds = _db.ExecuteDataTable(sqlCmd, new Dictionary<string, object>
            {
                { "@feedbackPrefix", feedbackPrefix + "%" }
            });

            int highestSequence = 0;
            foreach (DataRow row in feedbackIds.Rows)
            {
                string feedbackId = Convert.ToString(row[0], CultureInfo.InvariantCulture);
                if (feedbackId == null || feedbackId.Length != 7 ||
                    !feedbackId.StartsWith(feedbackPrefix, StringComparison.Ordinal) ||
                    !int.TryParse(feedbackId.Substring(4), NumberStyles.None, CultureInfo.InvariantCulture,
                        out int sequence) || sequence < 1 || sequence > 999)
                {
                    continue;
                }

                if (sequence > highestSequence) highestSequence = sequence;
            }

            return highestSequence;
        }

        public List<string> getOrderID(string id) //customer id
        {
            string sqlCmd =
                "SELECT orderID FROM order_ x, customer_account y WHERE x.customerAccountID = y.customerAccountID AND y.customerID = @customerID";
            var dt = _db.ExecuteDataTable(sqlCmd, new Dictionary<string, object>
            {
                { "@customerID", id }
            });

            List<string> orderID = new List<string>();
            for (int i = 0; i < dt.Rows.Count; i++)
            {
                orderID.Add(dt.Rows[i][0].ToString());
            }

            return orderID;
        }

        public DataTable getAllFeedback(bool isManager, string staffID)
        {
            string sqlCmd = "SELECT x.feedbackID, x.customerID, x.orderID, x.content, x.feedbackDate, x.staffID " +
                            "FROM feedback x LEFT JOIN order_ z ON x.orderID = z.orderID LEFT JOIN " +
                            "staff_account y ON y.staffAccountID = z.staffAccountID";
            Dictionary<string, object> parameters = null;

            if (!isManager)
            {
                sqlCmd += " WHERE y.staffID = @staffID";
                parameters = new Dictionary<string, object>
                {
                    { "@staffID", staffID }
                };
            }

            return _db.ExecuteDataTable(sqlCmd, parameters);
        }

        public bool AssignToSelf(string feedbackId, string staffId)
        {
            return (int)_db.ExecuteCommand(
                "UPDATE feedback SET staffID=@staff WHERE feedbackID=@id AND staffID IS NULL",
                new Dictionary<string, object> { { "@staff", staffId }, { "@id", feedbackId } },
                command => command.ExecuteNonQuery()) == 1;
        }

        public DataTable getFeedbackDetail(string feedbackID)
        {
            string sqlCmd =
                "SELECT feedBackID, customerID, orderID, content, feedbackDate FROM feedback WHERE feedBackID = @feedbackID";
            return _db.ExecuteDataTable(sqlCmd, new Dictionary<string, object>
            {
                { "@feedbackID", feedbackID }
            });
        }
    }
}
