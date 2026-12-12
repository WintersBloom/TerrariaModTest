using Terraria;
using Terraria.ModLoader;
using OurMod.Content.Buffs;
using OurMod.Content.Items.Weapons;

namespace OurMod.Players;

/// <summary>
/// 「手持葱鱼丸才召唤丛雨」的驱动逻辑。
/// ModPlayer：挂在玩家身上的逻辑容器，每个玩家各有一份实例，tML 自动注册。
/// 这里用的是 PostUpdate：所有原版玩家逻辑（含手持物品更新）都跑完之后调用。
/// </summary>
public class CongyuPetPlayer : ModPlayer
{
    public override void PostUpdate()
    {
        // 只在本地玩家身上判断（联机时其他玩家的手持状态由各自的客户端处理）
        if (Player.whoAmI != Main.myPlayer)
            return;

        // Player.HeldItem：当前选中的物品栏物品（Item 是 struct，这里是副本，只读）
        if (Player.HeldItem.type == ModContent.ItemType<Congyuwan>())
        {
            // 每 tick 续 2 tick：手持时 buff 一直不掉，放下武器约 2 tick 后过期，宠物随之消失
            Player.AddBuff(ModContent.BuffType<CongyuPetBuff>(), 2);
        }
    }
}
