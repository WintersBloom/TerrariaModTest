using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using OurMod.Players;

namespace OurMod.Content.Projectiles.Pets;

/// <summary>
/// 丛雨的护盾分身：不攻击，只绕着玩家转圈，给玩家提供额外的保护层数。
/// 层数、无敌帧、减伤都在 CongyuPetPlayer 里，这个弹幕只负责「看得见」。
/// </summary>
public class CongyuProtectOrb : ModProjectile
{
    /// <summary>绕玩家转的半径（像素），56 ≈ 3.5 格。</summary>
    private const float OrbitRadius = 56f;

    /// <summary>每 tick 转多少弧度，0.025 ≈ 每秒转 24°。</summary>
    private const float OrbitSpeed = 0.025f;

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

        // 三个分身均分一圈：0°、120°、240°，再加上公共的时间偏移让整体旋转
        float angle = Main.GameUpdateCount * OrbitSpeed + index * MathHelper.TwoPi / 3f;

        Vector2 orbitCenter = owner.Center + new Vector2(0f, -14f);
        Vector2 target = orbitCenter + new Vector2(OrbitRadius, 0f).RotatedBy(angle);

        // 插值而不是瞬移，看起来像飘过去
        Projectile.Center = Vector2.Lerp(Projectile.Center, target, 0.25f);

        // 贴图朝向：让「尖端」顺着切线方向（绕圈时像被甩着走）
        Projectile.rotation = angle + MathHelper.PiOver2;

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
