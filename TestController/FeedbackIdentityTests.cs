using System;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using LMCIS.Online_Ordering_Platform;
using LMCIS.controller;
using LMCIS.controller.Utilities;
using Xunit;

namespace TestController
{
    public class FeedbackIdentityTests
    {
        [Fact]
        public void SubmitFeedback_UsesSignedInCustomerAndSelectedOrder()
        {
            RunOnSta(() =>
            {
                var db = CreateDatabase(12, "OD2600001");
                var account = new FeedbackAccountController("LMC00999", true, db);
                using (var form = CreateForm(account, db, new feedbackController(db)))
                {
                    SetInput(form, "customer feedback", "OD2600001");

                    Assert.True(form.SubmitFeedback());

                    var insert = Assert.Single(db.Commands);
                    Assert.Equal(account.GetUid(), insert.Parameters["@customerID"]);
                    Assert.Equal("OD2600001", insert.Parameters["@orderID"]);
                    Assert.Equal("customer feedback", insert.Parameters["@content"]);
                    Assert.Equal(DateTime.Today, insert.Parameters["@feedbackDate"]);
                }
            });
        }

        [Theory]
        [InlineData("LMC00999", false)]
        [InlineData(null, true)]
        [InlineData("", true)]
        [InlineData("  ", true)]
        [InlineData("LMS00001", true)]
        public void SubmitFeedback_WithoutValidAuthenticatedCustomerDoesNotAccessDatabase(string userId,
            bool isLogin)
        {
            RunOnSta(() =>
            {
                var db = CreateDatabase(0);
                var account = new FeedbackAccountController(userId, isLogin, db);
                using (var form = CreateForm(account, db, new feedbackController(db)))
                {
                    SetInput(form, "must not be attributed", "N/A");

                    Assert.False(form.SubmitFeedback());

                    Assert.Empty(db.Commands);
                    Assert.Empty(db.Queries);
                }
            });
        }

        [Fact]
        public void SubmitFeedback_DefaultFormWithoutSessionDoesNotPersist()
        {
            RunOnSta(() =>
            {
                using (var form = new giveFeedback())
                {
                    SetInput(form, "must not be attributed", "N/A");

                    Assert.False(form.SubmitFeedback());
                }
            });
        }

        [Fact]
        public void FeedbackController_DisposeDoesNotDisposeBorrowedDatabase()
        {
            var db = CreateDatabase(0);
            var controller = new feedbackController(db);

            controller.Dispose();

            Assert.Equal(0, db.DisposeCount);
            Assert.Empty(controller.getOrderID("LMC00999"));
        }

        [Fact]
        public void FeedbackController_DisposeClosesFactoryCreatedDatabase()
        {
            var db = CreateDatabase(0);
            var controller = new feedbackController(() => db);

            controller.Dispose();

            Assert.Equal(1, db.DisposeCount);
        }

        [Fact]
        public void FormDispose_DisposesOwnedRepositoryButLeavesBorrowedRepositoryUsable()
        {
            RunOnSta(() =>
            {
                var ownedDatabase = CreateDatabase(0);
                var ownedController = new feedbackController(() => ownedDatabase);
                var ownedAccount = new FeedbackAccountController("LMC00999", true, ownedDatabase);
                using (var form = new giveFeedback(ownedAccount, new UIController(ownedAccount, ownedDatabase),
                           () => ownedController))
                {
                    SetInput(form, "customer feedback", "N/A");
                    Assert.True(form.SubmitFeedback());
                }
                Assert.Equal(1, ownedDatabase.DisposeCount);

                var borrowedDatabase = CreateDatabase(0);
                var borrowedController = new feedbackController(borrowedDatabase);
                var account = new FeedbackAccountController("LMC00999", false, borrowedDatabase);
                using (var form = CreateForm(account, borrowedDatabase, borrowedController)) { }

                Assert.Equal(0, borrowedDatabase.DisposeCount);
                Assert.Empty(borrowedController.getOrderID("LMC00999"));
            });
        }

        [Fact]
        public void FormDispose_DoesNotInvokeRepositoryFactoryWhenRepositoryWasNeverNeeded()
        {
            RunOnSta(() =>
            {
                var db = CreateDatabase(0);
                var account = new FeedbackAccountController("LMC00999", false, db);
                int factoryCalls = 0;
                using (var form = new giveFeedback(account, new UIController(account, db), () =>
                       {
                           factoryCalls++;
                           return new feedbackController(db);
                       })) { }

                Assert.Equal(0, factoryCalls);
                Assert.Equal(0, db.DisposeCount);
            });
        }

        [Fact]
        public void SubmitFeedback_RejectsOrderNotOwnedBySignedInCustomer()
        {
            RunOnSta(() =>
            {
                var db = CreateDatabase(0, "OD2600002");
                var account = new FeedbackAccountController("LMC00999", true, db);
                using (var form = CreateForm(account, db, new feedbackController(db)))
                {
                    SetInput(form, "customer feedback", "OD2600001");

                    Assert.False(form.SubmitFeedback());
                    Assert.Empty(db.Commands);
                    Assert.DoesNotContain(db.Queries, query => query.Sql.Contains("COUNT(*)"));
                }
            });
        }

        [Fact]
        public void SubmitFeedback_RejectsBlankOrderSelection()
        {
            RunOnSta(() =>
            {
                var db = CreateDatabase(0);
                var account = new FeedbackAccountController("LMC00999", true, db);
                using (var form = CreateForm(account, db, new feedbackController(db)))
                {
                    SetInput(form, "customer feedback", " ");

                    Assert.False(form.SubmitFeedback());
                    Assert.Empty(db.Commands);
                    Assert.Empty(db.Queries);
                }
            });
        }

        [Fact]
        public void FeedBackIdGenerator_UsesHighestCurrentYearSequenceAndSevenCharacterSchemaWidth()
        {
            var db = new RecordingDatabase();
            var year = DateTime.Now.ToString("yy", CultureInfo.InvariantCulture);
            db.Query = (sql, parameters) => FeedbackIds("FB" + year + "001", "FB" + year + "012");
            var controller = new feedbackController(db);

            var feedbackId = controller.FeedBackIdGenerator();

            Assert.Equal("FB" + DateTime.Now.ToString("yy", CultureInfo.InvariantCulture) + "013", feedbackId);
            Assert.Equal(7, feedbackId.Length);
            var sequenceQuery = Assert.Single(db.Queries);
            Assert.Equal("FB" + year + "%", sequenceQuery.Parameters["@feedbackPrefix"]);
        }

        [Fact]
        public void FeedBackIdGenerator_RejectsSequenceThatWouldExceedCharSeven()
        {
            var db = new RecordingDatabase();
            var year = DateTime.Now.ToString("yy", CultureInfo.InvariantCulture);
            db.Query = (sql, parameters) => FeedbackIds("FB" + year + "999");
            var controller = new feedbackController(db);

            Assert.Throws<InvalidOperationException>(() => controller.FeedBackIdGenerator());
        }

        [Fact]
        public void FeedBackIdGenerator_IgnoresMalformedAndZeroSequences()
        {
            var db = new RecordingDatabase();
            var year = DateTime.Now.ToString("yy", CultureInfo.InvariantCulture);
            db.Query = (sql, parameters) => FeedbackIds("FB" + year + "000", "FB" + year + "0A1",
                "FB" + year + "01", "FB" + year + "001EXTRA");
            var controller = new feedbackController(db);

            Assert.Equal("FB" + year + "001", controller.FeedBackIdGenerator());
        }

        [Fact]
        public void FeedBackIdGenerator_PropagatesSequenceQueryFailureInsteadOfReusingAnId()
        {
            var db = new RecordingDatabase
            {
                Query = (sql, parameters) => throw new InvalidOperationException("Sequence query failed.")
            };
            var controller = new feedbackController(db);

            var exception = Assert.Throws<InvalidOperationException>(() => controller.FeedBackIdGenerator());

            Assert.Equal("Sequence query failed.", exception.Message);
        }

        private static giveFeedback CreateForm(AccountController account, RecordingDatabase db,
            feedbackController controller)
        {
            return new giveFeedback(account, new UIController(account, db), controller);
        }

        private static void SetInput(giveFeedback form, string content, string orderId)
        {
            var feedbackText = (TextBox)FindControl(form, "tbFB");
            var orderCombo = (ComboBox)FindControl(form, "cmbOrder");
            feedbackText.Text = content;
            orderCombo.Items.Clear();
            if (!string.IsNullOrWhiteSpace(orderId))
            {
                orderCombo.Items.Add(orderId);
                orderCombo.SelectedIndex = 0;
            }
            else
            {
                orderCombo.SelectedIndex = -1;
            }
        }

        private static Control FindControl(Control parent, string name)
        {
            return parent.Controls.Find(name, true).Single();
        }

        private static DataTable FeedbackIds(params string[] feedbackIds)
        {
            var table = new DataTable();
            table.Columns.Add("feedbackID");
            foreach (var feedbackId in feedbackIds) table.Rows.Add(feedbackId);
            return table;
        }

        private static RecordingDatabase CreateDatabase(int highestSequence, params string[] orderIds)
        {
            var db = new RecordingDatabase();
            db.Query = (sql, parameters) =>
            {
                if (sql.Contains("SELECT feedbackID"))
                {
                    if (highestSequence == 0) return FeedbackIds();
                    var year = DateTime.Now.ToString("yy", CultureInfo.InvariantCulture);
                    return FeedbackIds("FB" + year + highestSequence.ToString("D3", CultureInfo.InvariantCulture));
                }
                var orders = new DataTable();
                orders.Columns.Add("orderID");
                foreach (var orderId in orderIds) orders.Rows.Add(orderId);
                return orders;
            };
            return db;
        }

        private static void RunOnSta(Action action)
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try { action(); }
                catch (Exception error) { failure = error; }
            }) { IsBackground = true };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(15)), "The STA operation did not complete.");
            if (failure != null) throw new Exception("The STA operation failed.", failure);
        }
    }

    internal sealed class FeedbackAccountController : AccountController
    {
        private readonly string userId;

        public FeedbackAccountController(string userId, bool isLogin, IDatabase database) : base(database)
        {
            this.userId = userId;
            IsLogin = isLogin;
        }

        public override string GetUid() => userId;
    }
}
