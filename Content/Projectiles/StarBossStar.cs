using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace OurMod.Content.Projectiles
{
    public class StarBossStar : ModProjectile
    {
        public override void SetDefaults()
        {
            Projectile.width = 40;
            Projectile.height = 40;
            Projectile.hostile = true;      // 敌对弹幕，会伤玩家
            Projectile.friendly = false;
            Projectile.penetrate = -1;      // 无限穿透（碰到玩家也不消失）
            Projectile.timeLeft = 360;      // 6 秒后自动消失，防止残留
            Projectile.tileCollide = false; // 可穿越物块
            Projectile.ignoreWater = false;     //速度会受液体影响
            Projectile.aiStyle = -1;        // 不用原版 AI，全手写
        }

        public override void AI(){
            Projectile.rotation+=0.3f;
        }
    }
}