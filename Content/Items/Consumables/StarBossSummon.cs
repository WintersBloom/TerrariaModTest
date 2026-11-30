using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace OurMod.Content.Items.Consumables
{
    public class StarBossSummon : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 26;
            Item.height = 28;
            Item.maxStack = 20;
            Item.useAnimation = 10;
            Item.useTime = 10;          //使用时间先设置短点，方便测试
            Item.useStyle = ItemUseStyleID.HoldUp;
            Item.consumable = true;
            Item.UseSound = SoundID.Roar;
        }

        public override bool? UseItem(Player player)
        {
            NPC Temp;
            NPC Temp_2=null;
            for(int i = 0; i < Main.maxNPCs; i++)
            {
                Temp=Main.npc[i];
                if(Temp.active && Temp.type == ModContent.NPCType<Content.NPCs.Bosses.StarBoss>()) Temp_2=Temp;
            }
            if(Temp_2==null)
            //上面是判断是否存在存活的目标BOSS，防止重复召唤
            {
                if (Main.netMode != NetmodeID.MultiplayerClient)        //禁止在多人模式下的客户端生成（放置服务端客户端不同步产生bug）
                {
                    //暂时没弄懂这个“SpawnOnPlayer”的生成逻辑，测下来好像就是原本BOSS一样的召唤生成逻辑
                    NPC.SpawnOnPlayer(player.whoAmI, ModContent.NPCType<Content.NPCs.Bosses.StarBoss>());
                }
                Main.NewText("StarBoss出现了！",new Color(255, 175, 0));     //生成时的文字提示
                return true;    //返回true值代表使用成功，然后消耗召唤物
            }
            else
            {
                return false;
            }
        }

        public override void AddRecipes()
        {
            Recipe recipe = CreateRecipe();
            recipe.AddIngredient(ItemID.FallenStar, 20);    //20个坠落之星
            recipe.AddIngredient(ItemID.Ectoplasm,3);       //3个灵气
            recipe.AddTile(TileID.LunarCraftingStation);    //需要远古操纵机
            recipe.Register();
        }
    }
}