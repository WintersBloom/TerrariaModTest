using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace OurMod.Content.Projectiles.Pets;

/// <summary>
/// 丛雨（骑在玩家头顶时）发射的绿色小弹幕。
/// 追踪算法照搬 RadianceLightBall：先挑目标存进 ai[1]，之后每 tick 朝目标加速。
/// 和辐光不同的地方：出手更快、追踪半径与最大速度都调小，做「宠物替主人补刀」的手感。
/// </summary>
public class CongyuProjectile : ModProjectile
{
    /// <summary>刚出手的这段时间不追踪，否则贴脸发射时会立刻贴着目标原地打转。</summary>
    private const int LaunchDelay = 6;

    /// <summary>最大追踪半径（像素），600 = 37 格半。</summary>
    private const float MaxDistance = 600f;

    /// <summary>每 tick 追加的速度（像素/帧）。</summary>
    private const float Acceleration = 1.6f;

    /// <summary>速度上限（像素/帧）。</summary>
    private const float MaxSpeed = 11f;

    /// <summary>三帧动画每帧停留多少 tick。</summary>
    private const int FrameDuration = 5;

    /// <summary>
    /// 贴图朝向偏移（弧度）。
    /// 这张图的「头部/尖端」画在左上方 45°，而 rotation = 0 时游戏把图当「朝右」处理，
    /// 所以要把图往顺时针方向补转 135°（= 180° - 45°），尖端才会指向上方画的速度方向。
    /// </summary>
    private const float SpriteRotationOffset = MathHelper.Pi * 0.75f;

    public override void SetStaticDefaults()
    {
        Main.projFrames[Type] = 3;   // 贴图 24×72 = 竖排 3 帧，每帧 24×24

        // TrailingMode：要不要让引擎记录历史位置（0 = 只记位置）
        ProjectileID.Sets.TrailingMode[Type] = 0;
        ProjectileID.Sets.TrailCacheLength[Type] = 10;
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;                 // 碰撞箱宽 = 单帧贴图宽
        Projectile.height = 24;                // 碰撞箱高 = 单帧贴图高
        Projectile.friendly = true;            // 友方弹幕
        Projectile.DamageType = DamageClass.Melee;   // 伤害类型跟武器一致（近战），这样饰品加成能吃到
        Projectile.penetrate = 1;              // 命中一个就消失
        Projectile.timeLeft = 180;             // 最多存在 3 秒
        Projectile.tileCollide = false;        // 可以穿墙（宠物弹幕不该被墙角卡住）
        Projectile.aiStyle = 0;                // 关闭原版 AI，全部自己写
        Projectile.light = 0.35f;              // 自带一点绿光
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override void AI()
    {
        Projectile.ai[0]++;   // 出生后经过的 tick 数

        // 绿色照明：三通道亮度，绿高红低
        Lighting.AddLight(Projectile.Center, 0.15f, 0.55f, 0.2f);

        // 三帧循环
        if (++Projectile.frameCounter >= FrameDuration)
        {
            Projectile.frameCounter = 0;
            Projectile.frame = (Projectile.frame + 1) % Main.projFrames[Type];
        }

        // 朝向：始终让贴图的尖端（左上 45°）对齐飞行方向
        // ToRotation()：把速度向量转成一个弧度角（0 = 正右，正值 = 顺时针）
        Projectile.rotation = Projectile.velocity.ToRotation() + SpriteRotationOffset;

        if (Projectile.ai[0] <= LaunchDelay)
            return;   // 出手瞬间先直飞

        // ---- 以下追踪逻辑照搬 RadianceLightBall，只改了参数 ----
        if (Projectile.ai[1] == 0f)
            Projectile.ai[1] = -1f;   // 0 是未初始化，转成 -1 表示「还没有目标」

        NPC target = null;

        // 1) 已有目标：检查是否还有效
        if (Projectile.ai[1] != -1f)
        {
            NPC cached = Main.npc[(int)Projectile.ai[1]];
            if (cached.active && !cached.friendly && !cached.dontTakeDamage
                && Vector2.Distance(Projectile.Center, cached.Center) <= MaxDistance)
                target = cached;
            else
                Projectile.ai[1] = -1f;
        }

        // 2) 没目标：全场找一个最近的
        if (Projectile.ai[1] == -1f)
        {
            float best = MaxDistance;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage)
                    continue;
                float d = Vector2.Distance(Projectile.Center, npc.Center);
                if (d > best)
                    continue;
                target = npc;
                Projectile.ai[1] = i;
                best = d;
            }
        }

        // 3) 朝目标加速，并封顶
        if (Projectile.ai[1] == -1f || target == null)
            return;

        Vector2 direction = Vector2.Normalize(target.Center - Projectile.Center);
        Projectile.velocity += direction * Acceleration;
        if (Projectile.velocity.Length() >= MaxSpeed)
            Projectile.velocity = Vector2.Normalize(Projectile.velocity) * MaxSpeed;
    }

    /// <summary>
    /// 命中敌怪时迸发绿色粒子。
    /// OnHitNPC 的签名在 1.4.4 带 NPC.HitInfo（命中信息）与 damageDone（实际造成的伤害）。
    /// </summary>
    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        SpawnGreenBurst(Projectile.Center, 14, 4f);
    }

    /// <summary>
    /// 消失时（命中、超时、撞墙都算）再补一小撮粒子。
    /// OnKill 的 timeLeft 参数 = 消失时剩余的时间。
    /// </summary>
    public override void OnKill(int timeLeft)
    {
        SpawnGreenBurst(Projectile.Center, 8, 2.5f);
    }

    /// <summary>
    /// 在指定位置向四周随机撒绿色粒子。
    /// count = 数量，speed = 最大初速度。
    /// </summary>
    private static void SpawnGreenBurst(Vector2 center, int count, float speed)
    {
        for (int i = 0; i < count; i++)
        {
            // NextVector2Circular：在圆形区域内取随机方向向量，单位是「半径」
            Vector2 velocity = Main.rand.NextVector2Circular(speed, speed);

            // 主体用 GreenFairy（绿色小精灵光点），掺一点 Grass（草屑）增加层次
            int dustType = (i % 4 == 0) ? DustID.Grass : DustID.GreenFairy;

            Dust dust = Dust.NewDustPerfect(center, dustType, velocity,
                Alpha: 30,
                newColor: Color.LimeGreen,
                Scale: Main.rand.NextFloat(0.9f, 1.4f));
            dust.noGravity = true;   // 不受重力，粒子才不会往下掉
        }
    }
}
