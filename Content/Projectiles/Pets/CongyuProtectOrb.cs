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
/// </summary>
public class CongyuProtectOrb : ModProjectile
{
    /// <summary>漂浮的基准半径（像素），56 ≈ 3.5 格。</summary>
    private const float FloatRadius = 56f;

    /// <summary>贴图朝向偏移（弧度）。这张图和丛雨水弹共用画法，左上 45° 是「朝前」。</summary>
    private const float SpriteRotationOffset = MathHelper.Pi * 0.75f;

    public override void SetStaticDefaults()
    {
        Main.projFrames[Type] = 1;                       // 单帧贴图，不做动画
        ProjectileID.Sets.TrailingMode[Type] = 2;        // 记录位置+旋转，给残影用
        ProjectileID.Sets.TrailCacheLength[Type] = 8;
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;        // 友方，这样不会伤害玩家
        Projectile.hostile = false;
        Projectile.damage = 0;             // 伤害 0 = 纯装饰，打到怪也不掉血
        Projectile.penetrate = -1;         // 永不因穿透次数消失
        Projectile.tileCollide = false;    // 穿墙，贴墙时不会卡住
        Projectile.ignoreWater = true;
        Projectile.netImportant = true;    // 联机时优先同步，避免队友看不到
        Projectile.timeLeft = 2;           // 每 tick 被 AI 重置，等于「一直活着直到主逻辑杀它」
    }

    /// <summary>
    /// 不做任何碰撞判定。
    /// 返回 false 之后引擎不会再问「有没有撞到方块/怪」，草和陶罐就不会被蹭破。
    /// </summary>
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        return false;
    }

    /// <summary>
    /// 不产生伤害。即使别处绕过 Colliding，这里也把伤害彻底关掉。
    /// </summary>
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
        // 每个分身有一个固定基准方位（三个均匀分开，但整体不旋转），
        // 只在自己的方位附近做小幅摆动，看起来像各自随机飘。
        float baseAngle = index * MathHelper.TwoPi / 3f;

        // 每个分身用互不相同的相位，避免三个同步摆动像机械臂
        float phase = index * 2.1f;

        // 三种不同频率的正弦叠加：
        //   angleOffset  → 左右小幅摆（±0.38 弧度 ≈ ±22°）
        //   radiusOffset → 靠近/远离呼吸（±7 像素）
        //   heightOffset → 上下浮动（±10 像素）
        float angleOffset = MathF.Sin(Main.GameUpdateCount * 0.030f + phase) * 0.38f;
        float radiusOffset = MathF.Sin(Main.GameUpdateCount * 0.047f + phase * 1.7f) * 7f;
        float heightOffset = MathF.Sin(Main.GameUpdateCount * 0.061f + phase * 2.3f) * 10f;

        float angle = baseAngle + angleOffset;
        float radius = FloatRadius + radiusOffset;

        Vector2 floatCenter = owner.Center + new Vector2(0f, -14f + heightOffset);
        Vector2 target = floatCenter + new Vector2(radius, 0f).RotatedBy(angle);

        // 插值跟过去，不要瞬移
        Projectile.Center = Vector2.Lerp(Projectile.Center, target, 0.16f);

        // 朝向：始终面朝玩家外侧，翻转时也不难看
        Projectile.rotation = (Projectile.Center - owner.Center).ToRotation() + SpriteRotationOffset;

        // 绿色光照
        Lighting.AddLight(Projectile.Center, 0.12f, 0.5f, 0.22f);

        // 偶尔掉几颗绿色小粒子，强化「发光」的感觉
        if (Main.rand.NextBool(8))
        {
            Dust dust = Dust.NewDustPerfect(Projectile.Center + Main.rand.NextVector2Circular(6f, 6f),
                DustID.GreenFairy, -Projectile.velocity * 0.2f, Alpha: 40,
                newColor: Color.LimeGreen, Scale: Main.rand.NextFloat(0.7f, 1.0f));
            dust.noGravity = true;
        }
    }

    /// <summary>
    /// 画拖尾残影。和丛雨水弹同一个套路：倒序、跳过 index 0、换算屏幕坐标。
    /// </summary>
    public override bool PreDraw(ref Color lightColor)
    {
        var texture = Terraria.GameContent.TextureAssets.Projectile[Type].Value;
        Vector2 origin = texture.Size() / 2f;

        for (int i = Projectile.oldPos.Length - 1; i > 0; i--)
        {
            if (Projectile.oldPos[i] == Vector2.Zero)
                continue;

            float progress = 1f - (float)i / Projectile.oldPos.Length;
            float alpha = 0.28f * progress * progress;
            Vector2 drawPos = Projectile.oldPos[i] + Projectile.Size / 2f - Main.screenPosition;

            Main.EntitySpriteDraw(texture, drawPos, null,
                Color.LimeGreen * alpha, Projectile.oldRot[i], origin,
                Projectile.scale * (0.6f + 0.4f * progress), Microsoft.Xna.Framework.Graphics.SpriteEffects.None, 0f);
        }

        return true;
    }
}
