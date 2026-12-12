using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using OurMod.Content.Buffs;
using OurMod.Players;

namespace OurMod.Content.Items.Weapons;

/// <summary>
/// 葱鱼丸：既是近战武器，也是丛雨的召唤器。
/// 拿在手上时丛雨会跟过来（逻辑在 CongyuPetPlayer）；右键可以让它骑到头顶。
/// </summary>
public class Congyuwan : ModItem
{
    public override void SetDefaults()
    {
        Item.width = 87;                        // width：碰撞箱宽（像素），等于贴图宽
        Item.height = 90;                       // height：碰撞箱高（像素）
        Item.damage = 20;                       // damage：基础伤害
        Item.DamageType = DamageClass.Melee;    // DamageClass.Melee：近战伤害类型
        Item.useStyle = ItemUseStyleID.Swing;   // Swing：挥舞动画（剑的标准挥法）
        Item.useTime = 20;                      // useTime：攻击间隔，单位 tick，20 tick = 1/3 秒
        Item.useAnimation = 20;                 // useAnimation：挥动动画时长，一般跟着 useTime
        Item.knockBack = 6f;                    // knockBack：击退力度
        Item.value = 10000;                     // value：价值，单位铜币（10000 = 1 银币）
        Item.rare = ItemRarityID.Blue;          // rare：稀有度，决定名字颜色
        Item.UseSound = SoundID.Item1;          // UseSound：挥动时的音效
        Item.autoReuse = true;                  // autoReuse：按住左键自动连续挥
        Item.maxStack = 1;                      // maxStack：堆叠上限，武器固定 1
        Item.scale = 1f;                        // scale：绘制缩放，1 = 原尺寸
    }

    /// <summary>
    /// 允许右键产生「第二功能」。
    /// 原版机制：返回 true 后，玩家右键时 Player.altFunctionUse 会被设成 2，
    /// 然后 UseItem 里就能靠它区分左右键。
    /// </summary>
    public override bool AltFunctionUse(Player player) => true;

    /// <summary>
    /// 使用物品时调用。返回值：
    /// true = 算用掉了（会走冷却），false = 阻止这次使用，null = 按原版默认走。
    /// </summary>
    public override bool? UseItem(Player player)
    {
        if (player.altFunctionUse == 2)   // 2 = 右键
        {
            var mp = player.GetModPlayer<CongyuPetPlayer>();
            mp.OnHead = !mp.OnHead;       // 在「跟着跑」和「骑头顶」之间切换

            // 骑到头顶时收掉护盾（层数、buff、绕圈的分身全部清空）
            if (mp.OnHead)
                mp.ClearProtect();

            // 清掉挥动动画，并压一个 30 tick 的冷却，
            // 否则按住右键会每 20 tick 又切一次，看起来像抽搐。
            player.itemAnimation = 0;
            player.itemTime = 30;
            return true;
        }

        return null;   // 左键：照常挥剑
    }

    /// <summary>
    /// 计算对一个敌怪的最终伤害时调用（在扣血之前）。
    /// 目标身上有「丛雨的愤怒」就把最终伤害乘 1.15。
    /// </summary>
    public override void ModifyHitNPC(Player player, NPC target, ref NPC.HitModifiers modifiers)
    {
        // HasBuff(int)：NPC 身上有没有指定 buff；ModContent.BuffType<T>() 把类型转成 buff 的整数 ID
        if (target.HasBuff(ModContent.BuffType<CongyuAngry>()))
        {
            // FinalDamage：伤害结算链里的最后一步乘数，在这里改最保险
            // （前面的攻击力、暴击、防御都算完，直接放大结果）
            modifiers.FinalDamage *= 1.15f;
        }
    }

    /// <summary>
    /// PVP 打玩家时的伤害倍率。逻辑同上，只是目标类型换成 Player。
    /// </summary>
    public override void ModifyHitPvp(Player player, Player target, ref Player.HurtModifiers modifiers)
    {
        if (target.HasBuff(ModContent.BuffType<CongyuAngry>()))
            modifiers.FinalDamage *= 1.15f;
    }
}