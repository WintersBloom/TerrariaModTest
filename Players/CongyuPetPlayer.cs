using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using OurMod.Content.Items.Weapons;
using OurMod.Content.Projectiles.Pets;

namespace OurMod.Players;

/// <summary>
/// 「手持葱鱼丸才召唤丛雨」的驱动逻辑。
/// ModPlayer：挂在玩家身上的逻辑容器，每个玩家各有一份实例，tML 自动注册。
/// 这里用 PostUpdate：所有原版玩家逻辑（含手持物品更新）都跑完之后调用。
///
/// 为什么不走 buff 了：玩家身上 buff 栏位是有限的（44 格 + mod 扩展），
/// 装了东方小伙伴这类宠物 mod 后经常是满的。AddBuff 在栏位满时会「踢掉一个增益腾位置」，
/// 下一 tick 又被加回来，于是每 tick 都响一次获得 buff 的音效。
/// 直接用 ModPlayer 生成弹幕就完全绕开 buff 数组，不会和任何宠物 mod 抢位置。
/// </summary>
public class CongyuPetPlayer : ModPlayer
{
    /// <summary>
    /// 丛雨是否骑在玩家头顶。由葱鱼丸的右键切换（Congyuwan.RightClick 里改它）。
    /// 这个状态属于「某个玩家」，所以放在 ModPlayer 上，宠物那边通过 GetModPlayer 读。
    /// </summary>
    public bool OnHead;

    public override void PostUpdate()
    {
        // 只在本地玩家身上判断（联机时其他玩家的手持状态由各自的客户端处理）
        if (Player.whoAmI != Main.myPlayer)
            return;

        // Player.HeldItem：当前选中的物品栏物品（Item 是 struct，这里是副本，只读）
        if (Player.HeldItem.type != ModContent.ItemType<Congyuwan>())
            return;

        int petType = ModContent.ProjectileType<CongyuPet>();
        if (Player.ownedProjectileCounts[petType] <= 0)
        {
            // GetSource_ItemUse：声明「这个弹幕是使用某物品产生的」，用于伤害归因
            Projectile.NewProjectile(Player.GetSource_ItemUse(Player.HeldItem),
                Player.Center, Vector2.Zero, petType, 0, 0f, Player.whoAmI);
        }
    }

    /// <summary>
    /// 复活时清掉「骑在头上」的状态，否则重生后宠物直接落在头顶。
    /// OnRespawn：玩家从死亡状态复活的那一刻，只调用一次。
    /// </summary>
    public override void OnRespawn()
    {
        OnHead = false;
    }
}
