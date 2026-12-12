using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using OurMod.Content.Items.Weapons;

namespace OurMod.Content.Projectiles.Pets;

/// <summary>
/// 丛雨宠物（跟随玩家的小人）。
/// ModProjectile：弹幕/宠物/召唤物的基类，tML 自动注册并分配类型 ID。
/// 和 TouhouPets 的写法一致的地方：Main.projPet[Type] = true、跟随点用 Offset + 速度平滑、spriteDirection 按速度/玩家朝向切。
/// 不同的地方：不继承它的 BasicTouhouPet（那个基类带对话系统、跨 mod 交互、520 行，我们不需要）。
/// </summary>
public class CongyuPet : ModProjectile
{
    /// <summary>跟随点在玩家身上偏移多少格（负数 = 玩家朝右时站在左边）。</summary>
    private const float FollowOffsetX = -48f;
    private const float FollowOffsetY = -16f;

    /// <summary>离玩家超过这个距离就直接瞬移过去，防止被甩掉。</summary>
    private const float TeleportDistance = 1200f;

    /// <summary>走路帧数：贴图前 3 帧（0/1/2）是睁眼走路，后 2 帧（3/4）是闭眼。</summary>
    private const int WalkFrameCount = 3;

    /// <summary>走路每帧停留多少 tick。</summary>
    private const int WalkFrameDuration = 8;

    /// <summary>正在眨眼时还剩多少 tick；0 表示没在眨。</summary>
    private int blinkTimer;

    /// <summary>这只是在谁的客户端上。Projectile.owner 是生成者玩家下标。</summary>
    public Player Owner => Main.player[Projectile.owner];

    public override void SetStaticDefaults()
    {
        Main.projFrames[Type] = 5;    // 贴图竖排 5 帧（48×260 = 5 × 48×52）
        Main.projPet[Type] = true;    // 标记为宠物：会被 F11 隐藏宠物开关影响、也能被宠物染料染色
    }

    public override void SetDefaults()
    {
        Projectile.width = 48;        // 碰撞箱宽：等于单帧贴图宽
        Projectile.height = 52;       // 碰撞箱高：等于单帧贴图高
        Projectile.friendly = true;   // 友方弹幕（不会误伤玩家）
        Projectile.penetrate = -1;    // -1 = 无限穿透，宠物本来就不碰怪
        Projectile.tileCollide = false;  // 不撞方块，否则会卡在墙里
        Projectile.ignoreWater = true;   // 水里不减速度
        Projectile.netImportant = true;  // 联机时强制同步给其他玩家
        Projectile.timeLeft = 2;      // 每 tick 都重置，永远不过期
    }

    public override void AI()
    {
        Player player = Owner;

        // 1) 只认「手里拿着葱鱼丸」这一个条件：拿着 → 一定活着；放下 → 立刻 Kill。
        //    生成逻辑在 CongyuPetPlayer 里，同样只看手持，所以不会出现「Kill 完又被重建」的来回闪。
        bool holding = player.HeldItem.type == ModContent.ItemType<Congyuwan>();
        if (!holding)
        {
            Projectile.Kill();
            return;
        }
        Projectile.timeLeft = 2;   // 续命，防止 2 tick 后自然消失

        // 2) 跟着玩家跑：目标点 = 玩家中心 + 偏移（玩家朝左时偏移取反，宠物就换边）
        Projectile.tileCollide = false;
        Vector2 target = player.MountedCenter + new Vector2(FollowOffsetX * player.direction, FollowOffsetY + player.gfxOffY);

        float dist = Vector2.Distance(Projectile.Center, target);
        if (dist > TeleportDistance)
        {
            Projectile.Center = target;   // 太远直接瞬移
            Projectile.velocity = Vector2.Zero;
        }

        Vector2 toTarget = target - Projectile.Center;
        if (toTarget != Vector2.Zero)
        {
            if (toTarget.Length() < 1f)
                Projectile.velocity = toTarget;                 // 贴脸了就轻轻靠过去
            else
                Projectile.velocity = toTarget * 0.01f * 14f;   // 0.01 × 距离 × 速度系数，越远跑越快
        }

        // 3) 转向。贴图是「正面」的，spriteDirection 只决定要不要水平镜像；
        //    用户反馈默认值下左右是反的，所以这里统一取反。
        if (dist <= 100f)
            Projectile.spriteDirection = -player.direction;
        else if (Projectile.velocity.X > 0.25f)
            Projectile.spriteDirection = -1;
        else if (Projectile.velocity.X < -0.25f)
            Projectile.spriteDirection = 1;

        // 4) 动画：平时循环前 3 帧走路；每隔一会儿随机眨一次眼（播后 2 帧）
        UpdateAnimation();

        // 5) 贴图是正面站姿，不加旋转摇摆（转了会像摔倒），固定 0
        Projectile.rotation = 0f;
    }

    /// <summary>
    /// 帧动画：走路循环 0→1→2，随机概率进入眨眼，眨眼时按 3→4 播一遍再回走路。
    /// </summary>
    private void UpdateAnimation()
    {
        if (blinkTimer > 0)
        {
            // 眨眼阶段：前 4 tick 用第 3 帧（半闭），后 4 tick 用第 4 帧（全闭）
            blinkTimer--;
            if (blinkTimer <= 0)
            {
                Projectile.frame = 0;        // 眨完眼回到第一帧，避免从闭眼帧直接跳到第 2 帧
                Projectile.frameCounter = 0;
                return;
            }
            Projectile.frame = (blinkTimer >= 4) ? 3 : 4;
            return;
        }

        // 走路阶段：每 WalkFrameDuration tick 前进一帧，只在 0..2 之间循环
        if (++Projectile.frameCounter >= WalkFrameDuration)
        {
            Projectile.frameCounter = 0;
            Projectile.frame = (Projectile.frame + 1) % WalkFrameCount;
        }

        // 每 tick 1/150 的概率开始眨眼：约 150/60 ≈ 2.5 秒一次
        if (Main.rand.NextBool(150))
            blinkTimer = 8;
    }
}
