using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using LMCIS;
using Xunit;

namespace TestController
{
    public class CatalogTests
    {
        [Fact]
        public void IndependentCatalogSupportsRetailPhotosAndRejectsTraversal()
        {
            var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
            var products = Directory.CreateDirectory(Path.Combine(root, "products")).FullName;
            try
            {
                File.WriteAllText(Path.Combine(root, "brand.json"),
                    "{\"company\":\"Paper\",\"system\":\"Shop\",\"invoiceName\":\"Paper Ltd\"}");
                Assert.Equal("Paper", BrandProfile.Read(root).company);
                var file = Path.Combine(products, "PEN-01.png");
                using (var image = new Bitmap(8, 4)) image.Save(file, ImageFormat.Png);
                using (var image = Catalog.LoadPhoto(root, "PEN-01"))
                {
                    File.Move(file, Path.Combine(root, "outside.png"));
                    Assert.Equal(8, image.Width);
                }
                Assert.Null(Catalog.LoadPhoto(root, "../outside"));
                Assert.Null(Catalog.LoadPhoto(root, "missing"));
                File.Move(Path.Combine(root, "outside.png"), Path.Combine(products, "placeholder.png"));
                using (var image = Catalog.LoadPhoto(root, "missing")) Assert.Equal(4, image.Height);
                File.WriteAllText(Path.Combine(root, "brand.json"), "{}");
                Assert.Throws<InvalidDataException>(() => BrandProfile.Read(root));
            }
            finally { Directory.Delete(root, true); }
        }
    }
}
