using System;
using System.Drawing;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using LMCIS.Utilities;

namespace LMCIS
{
    public sealed class BrandProfile
    {
        public string company { get; set; }
        public string system { get; set; }
        public string invoiceName { get; set; }
        public string address { get; set; }
        public string contact { get; set; }

        public static BrandProfile Read(string folder)
        {
            var profile = JsonSerializer.Deserialize<BrandProfile>(
                File.ReadAllText(Path.Combine(folder, "brand.json")));
            if (profile == null || string.IsNullOrWhiteSpace(profile.company) ||
                string.IsNullOrWhiteSpace(profile.system) || string.IsNullOrWhiteSpace(profile.invoiceName))
                throw new InvalidDataException("Set company, system and invoiceName in brand.json.");
            return profile;
        }
    }

    public static class Catalog
    {
        private static readonly string Root = Path.GetFullPath(Environment.GetEnvironmentVariable("WAREHOUSE_CATALOG")
            ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "catalog"));
        private static readonly Lazy<BrandProfile> Brand = new Lazy<BrandProfile>(() => BrandProfile.Read(Root));
        private static readonly Lazy<Icon> IconFile = new Lazy<Icon>(() =>
        {
            var path = Path.Combine(Root, "icon.ico");
            if (!File.Exists(path)) return null;
            using (var file = File.OpenRead(path))
            using (var icon = new Icon(file)) return (Icon)icon.Clone();
        });
        public static BrandProfile Profile => Brand.Value;
        public static string Title => Profile.company + " " + Profile.system;
        public static Icon WindowIcon => IconFile.Value;

        private sealed class Photo { public Bitmap Image; }
        private static readonly ConditionalWeakTable<PictureBox, Photo> Photos =
            new ConditionalWeakTable<PictureBox, Photo>();

        public static Bitmap LoadPhoto(string folder, string sku)
        {
            var products = Path.Combine(folder, "products");
            if (sku != null && Regex.IsMatch(sku, @"\A[A-Za-z0-9][A-Za-z0-9_-]{0,63}\z") &&
                !Regex.IsMatch(sku, @"\A(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])\z", RegexOptions.IgnoreCase))
            {
                var path = Path.Combine(products, sku + ".png");
                if (File.Exists(path)) return OwnedImage.LoadDetached(path);
            }
            var placeholder = Path.Combine(products, "placeholder.png");
            return File.Exists(placeholder) ? OwnedImage.LoadDetached(placeholder) : null;
        }

        public static void SetPhoto(PictureBox box, string sku)
        {
            var photo = Photos.GetValue(box, control =>
            {
                var state = new Photo();
                OwnedImage.TrackDisposal(control, () => state.Image);
                return state;
            });
            OwnedImage.Replace(box, ref photo.Image, LoadPhoto(Root, sku));
        }
    }
}
