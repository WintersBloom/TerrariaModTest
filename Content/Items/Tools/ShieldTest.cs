using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using OurMod.Content.Others;

namespace OurMod.Content.Items.Tools
{
    public class ShieldTest : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 24;
            Item.height = 24;
            Item.useStyle = ItemUseStyleID.HoldUp;
            Item.useTime = 20;
            Item.useAnimation = 20;
            Item.useTurn = true;
            Item.autoReuse = false;
            Item.consumable = false;
            Item.maxStack = 1;
            Item.value = 0;
            Item.rare = ItemRarityID.White;
        }

        public override bool? UseItem(Player player)
        {
            player.GetModPlayer<ShieldPlayer>().AddShield(100);
            return true;
        }
    }
}

//这个物品只用于测试护盾功能是否正常实现