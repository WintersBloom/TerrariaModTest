using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using OurMod.Players;

namespace OurMod.Content.Projectiles.Pets;

/// <summary>
/// 丛雨的护盾分身：不攻击、不碰撞，只在玩家周围漂浮，给玩家提供额外的保护层数。
/// 层数、无敌帧、减伤都在 CongyuPetPlayer 里，这个弹幕只负责「看得见」。
///
/// 绘制顺序：这里设了 hide = true，自己不画，改由 CongyuPet 的 PreDraw 统一画。
/// 这样丛雨本体永远盖在分身上面。
/// </summary>
public class CongyuProtectOrb : ModProjectile
{
    /// <summary>漂浮的基准半径（像素），56 ≈ 3.5 格。</summary>
    public const float FloatRadius = 56f;

    /// <summary>贴图尺寸的一半（24×24 贴图），绘制时当旋转原点。</summary>
    public const float HalfSize = 12f;

    public override void SetStaticDefaults()
    {
        Main.projFrames[Type] = 1;   // 单帧贴图
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;        // 友方，这样不会伤害玩家
        Projectile.hostile = false;
        Projectile.damage = 0;             // 伤害 0 = 纯装饰
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.netImportant = true;
        Projectile.timeLeft = 2;           // 每 tick 被 AI 重置

        // 关键：不参与默认绘制。由 CongyuPet 的 PreDraw 先画它、再画丛雨，
        // 从而保证「丛雨在分身上面」这个层级关系。
        Projectile.hide = true;
    }

    /// <summary>
    /// 不做任何碰撞判定。
    /// 返回 false 之后引擎不会再问「有没有撞到方块/怪」，草和陶罐就不会被蹭破。
    /// </summary>
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        return false;
    }

    /// <summary>不产生伤害，第二道保险。</summary>
    public override bool? CanDamage()
    {
        return false;
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        var mp = owner.GetModPlayer<CongyuPetPlayer>();

        // 主人死了、切到头顶模式、或者没拿丛雨丸 → 立刻消失
        if (owner.dead || mp.OnHead || !mp.IsFollowing)
        {
            Projectile.Kill();
            return;
        }

        Projectile.timeLeft = 2;   // 续命

        // ai[0] 是「第几号分身」，由 CongyuPetPlayer 生成时写入
        int index = (int)Projectile.ai[0];

        // ---- 漂浮而不是绕圈 ----
        // 每个分身固定占一个方位（三份均分一周），整体不旋转，只在自己方位附近小幅摆动。
        float baseAngle = index * MathHelper.TwoPi / 3f;
        float phase = index * 2.1f;

        float angleOffset = MathF.Sin(Main.GameUpdateCount * 0.030f + phase) * 0.38f;
        float radiusOffset = MathF.Sin(Main.GameUpdateCount * 0.047f + phase * 1.7f) * 7f;
        float heightOffset = MathF.Sin(Main.GameUpdateCount * 0.061f + phase * 2.3f) * 10f;

        float angle = baseAngle + angleOffset;
        float radius = FloatRadius + radiusOffset;

        Vector2 floatCenter = owner.Center + new Vector2(0f, -14f + heightOffset);
        Vector2 target = floatCenter + new Vector2(radius, 0f).RotatedBy(angle);

        Projectile.Center = Vector2.Lerp(Projectile.Center, target, 0.16f);

        // 朝向：三个分身都保持原图方向，不旋转
        Projectile.rotation = 0f;

        // 绿色光照
        Lighting.AddLight(Projectile.Center, 0.12f, 0.5f, 0.22f);

        // 偶尔掉几颗绿色小粒子
        if (Main.rand.NextBool(8))
        {
            Dust dust = Dust.NewDustPerfect(Projectile.Center + Main.rand.NextVector2Circular(6f, 6f),
                DustID.GreenFairy, -Projectile.velocity * 0.2f, Alpha: 40,
                newColor: Color.LimeGreen, Scale: Main.rand.NextFloat(0.7f, 1.0f));
            dust.noGravity = true;
        }
    }
}
