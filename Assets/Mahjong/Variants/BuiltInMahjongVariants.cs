using Mahjong.Variants.Sichuan;

namespace Mahjong.Variants
{
    public static class BuiltInMahjongVariants
    {
        public static void RegisterAll()
        {
            SichuanMahjongVariant.Register();
        }
    }
}
