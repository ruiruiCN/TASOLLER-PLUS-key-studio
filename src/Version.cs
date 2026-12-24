using System.Reflection;
using Tslp;

[assembly: AssemblyTitle(Product.Name)]
[assembly: AssemblyProduct(Product.Name)]
[assembly: AssemblyDescription("1K–16K 分区灯光与键盘映射")]
[assembly: AssemblyVersion(Product.Assembly)]
[assembly: AssemblyFileVersion(Product.File)]
[assembly: AssemblyInformationalVersion(Product.Version)]

namespace Tslp {
    internal static partial class Product {
        internal const string Name = "TASOLLER PLUS key studio";
    }
}
