using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Configuration;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Xml;

namespace LMCIS
{
    public sealed class DevelopmentAccountStore
    {
        public static DevelopmentAccountStore Default { get; } = new DevelopmentAccountStore();
        private const int MaximumFileSize = 1024 * 1024;
        private const int MaximumCredentialLength = 4096;
        private static readonly object FileLock = new object();
        private readonly Func<byte[], byte[]> protect;
        private readonly Func<byte[], byte[]> unprotect;
        private readonly NameValueCollection settings;
        private bool corrupt;

        public DevelopmentAccountStore(string filePath = null,
            Func<byte[], byte[]> protect = null,
            Func<byte[], byte[]> unprotect = null,
            NameValueCollection settings = null)
        {
            FilePath = filePath ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "LMCIS", "Development", "accounts.dat");
            this.protect = protect ?? Protect;
            this.unprotect = unprotect ?? Unprotect;
            this.settings = settings;
        }

        public string FilePath { get; private set; }

        public void Save(string role, string userId, string password)
        {
            ValidateRole(role);
            if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(password))
                throw new ArgumentException("Enter both a user ID and password before saving.");
            if (userId.Length > MaximumCredentialLength || password.Length > MaximumCredentialLength)
                throw new ArgumentException("The user ID or password is too long.");
            lock (FileLock)
            {
                var accounts = ReadAccounts();
                if (corrupt)
                    throw new InvalidOperationException("The saved developer accounts file could not be read. It was left unchanged; move or repair it before saving.");
                accounts[role] = new DevelopmentLogin(userId.Trim(), password);
                WriteAccounts(accounts);
            }
        }

        public DevelopmentLogin Get(string role, bool developmentModeEnabled)
        {
            bool ignored;
            return Get(role, developmentModeEnabled, out ignored);
        }

        public DevelopmentLogin Get(string role, bool developmentModeEnabled, out bool localStoreCorrupt)
        {
            localStoreCorrupt = false;
            if (!developmentModeEnabled || !IsSupportedRole(role)) return null;
            lock (FileLock)
            {
                var accounts = ReadAccounts();
                localStoreCorrupt = corrupt;
                DevelopmentLogin saved;
                if (accounts.TryGetValue(role, out saved)) return saved;
            }
            var source = settings ?? ConfigurationManager.AppSettings;
            DevelopmentLogin configured;
            return DevelopmentAccounts.TryGetLogin(source, role, true, out configured) ? configured : null;
        }

        public void Clear(string role)
        {
            ValidateRole(role);
            lock (FileLock)
            {
                var accounts = ReadAccounts();
                if (corrupt)
                    throw new InvalidOperationException("The saved developer accounts file could not be read. It was left unchanged; move or repair it before clearing an account.");
                if (!accounts.Remove(role)) return;
                if (accounts.Count == 0)
                {
                    if (File.Exists(FilePath)) File.Delete(FilePath);
                }
                else WriteAccounts(accounts);
            }
        }

        private Dictionary<string, DevelopmentLogin> ReadAccounts()
        {
            corrupt = false;
            var result = new Dictionary<string, DevelopmentLogin>(StringComparer.Ordinal);
            if (!File.Exists(FilePath)) return result;
            try
            {
                var encrypted = File.ReadAllBytes(FilePath);
                if (encrypted.Length == 0 || encrypted.Length > MaximumFileSize) throw new InvalidDataException();
                var clear = unprotect(encrypted);
                if (clear == null || clear.Length > MaximumFileSize) throw new InvalidDataException();
                var document = new XmlDocument { XmlResolver = null };
                using (var reader = XmlReader.Create(new MemoryStream(clear), new XmlReaderSettings
                {
                    DtdProcessing = DtdProcessing.Prohibit,
                    XmlResolver = null,
                    MaxCharactersInDocument = MaximumFileSize
                })) document.Load(reader);
                if (document.DocumentElement == null || document.DocumentElement.Name != "accounts")
                    throw new InvalidDataException();
                foreach (XmlNode child in document.DocumentElement.ChildNodes)
                    if (child.NodeType != XmlNodeType.Element || child.Name != "account") throw new InvalidDataException();
                foreach (XmlNode node in document.SelectNodes("/accounts/account"))
                {
                    var role = node.Attributes?["role"]?.Value;
                    var userId = node.SelectSingleNode("userId")?.InnerText;
                    var password = node.SelectSingleNode("password")?.InnerText;
                    if (!IsSupportedRole(role) || string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(password) ||
                        userId.Length > MaximumCredentialLength || password.Length > MaximumCredentialLength || result.ContainsKey(role))
                        throw new InvalidDataException();
                    result.Add(role, new DevelopmentLogin(userId, password));
                }
                return result;
            }
            catch
            {
                corrupt = true;
                return new Dictionary<string, DevelopmentLogin>(StringComparer.Ordinal);
            }
        }

        private void WriteAccounts(Dictionary<string, DevelopmentLogin> accounts)
        {
            var document = new XmlDocument();
            var root = document.CreateElement("accounts");
            document.AppendChild(root);
            foreach (var role in DevelopmentAccounts.Roles)
            {
                DevelopmentLogin login;
                if (!accounts.TryGetValue(role, out login)) continue;
                var account = document.CreateElement("account");
                account.SetAttribute("role", role);
                var user = document.CreateElement("userId"); user.InnerText = login.UserId; account.AppendChild(user);
                var password = document.CreateElement("password"); password.InnerText = login.Password; account.AppendChild(password);
                root.AppendChild(account);
            }
            byte[] encrypted;
            using (var stream = new MemoryStream())
            {
                document.Save(stream);
                var clear = stream.ToArray();
                if (clear.Length > MaximumFileSize) throw new InvalidOperationException("The saved developer accounts exceed the supported size.");
                encrypted = protect(clear);
            }
            if (encrypted == null || encrypted.Length == 0 || encrypted.Length > MaximumFileSize)
                throw new InvalidOperationException("The developer accounts could not be protected for storage.");
            var directory = Path.GetDirectoryName(FilePath);
            Directory.CreateDirectory(directory);
            var temporary = FilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    file.Write(encrypted, 0, encrypted.Length);
                    file.Flush(true);
                }
                if (File.Exists(FilePath)) File.Replace(temporary, FilePath, null);
                else File.Move(temporary, FilePath);
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }

        private static byte[] Protect(byte[] value) => ProtectedData.Protect(value, null, DataProtectionScope.CurrentUser);
        private static byte[] Unprotect(byte[] value) => ProtectedData.Unprotect(value, null, DataProtectionScope.CurrentUser);
        private static bool IsSupportedRole(string role) => !string.IsNullOrWhiteSpace(role) && DevelopmentAccounts.Roles.Contains(role);
        private static void ValidateRole(string role)
        {
            if (!IsSupportedRole(role)) throw new ArgumentException("Choose a supported developer role.", nameof(role));
        }
    }
}
