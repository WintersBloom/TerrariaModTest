using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using OurMod.Content.Items.Weapons;
using OurMod.Content.Projectiles.Pets;

namespace OurMod.Content.Buffs;

/// <summary>
/// 丛雨宠物 buff。
/// ModBuff：增益/减益的基类，一个类就是一个 buff，tML 自动注册并分配 ID。
/// 作用时机：玩家身上带着这个 buff 时，它的 Update 每 tick 都会被调用一次。
/// </summary>
public class CongyuPetBuff : ModBuff
{
    public override void SetStaticDefaults()
    {
        Main.buffNoTimeDisplay[Type] = true;   // 不显示剩余秒数（宠物 buff 都是永久的，显示秒数很奇怪）
        Main.vanityPet[Type] = true;           // 标记为「装饰性宠物」，死亡不会掉、也不会被右键取消
    }

    /// <summary>
    /// 每 tick 调用。负责「手里拿着葱鱼丸、但宠物不在场」时补生成一只。
    /// ref int buffIndex：当前 buff 在这个玩家 buff 数组里的下标。
    /// </summary>
    public override void Update(Player player, ref int buffIndex)
    {
        // 这里故意不写 player.buffTime[buffIndex] = 18000;
        // 因为「手持才召唤」要求放下武器后 buff 自然过期，时间由 CongyuPetPlayer 每 tick 续。

        // 放下武器就不再补生成：否则宠物刚被 Kill，这里又立刻造一只，会来回闪、音响个不停
        if (player.HeldItem.type != ModContent.ItemType<Congyuwan>())
            return;

        int petType = ModContent.ProjectileType<CongyuPet>();   // ProjectileType<T>()：拿泛型类型对应的 int ID
        if (player.ownedProjectileCounts[petType] <= 0 && player.whoAmI == Main.myPlayer)
        {
            // GetSource_Buff：声明「这个弹幕是 buff 生成的」，用于伤害归因/统计
            Projectile.NewProjectile(player.GetSource_Buff(buffIndex), player.Center, Vector2.Zero, petType, 0, 0f, player.whoAmI);
        }
    }
}
