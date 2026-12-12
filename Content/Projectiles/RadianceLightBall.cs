using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;   // BlendState：混合模式；SpriteBatch：绘制
using Terraria;
using Terraria.Graphics;                 // VertexStrip：把一串位置点编成一条三角形带，用来画拖尾
using Terraria.ID;
using Terraria.ModLoader;
namespace OurMod.Content.Projectiles
{
    public class RadianceLightBall:ModProjectile
    {
        //基础设置
        public override void SetDefaults()
        {
            Projectile.width = 40;
            Projectile.height = 40;
            Projectile.friendly = true;
            Projectile.DamageType = DamageClass.Magic;
            Projectile.penetrate = 1;           // 只命中一次就消失
            Projectile.timeLeft = 300;          // 最大存在5秒
            Projectile.tileCollide = false;     // 可穿墙
            Projectile.aiStyle = 0;             // 关闭原版 AI
            Projectile.usesLocalNPCImmunity = true; // 开启局部无敌帧
            Projectile.localNPCHitCooldown = -1;    // -1局部无敌帧，对一个敌怪只能造成一次伤害（爆炸伤害独立计算）
        }

        // SetStaticDefaults：注册时执行一次，设置"类型级别"的数据（拖尾记录模式这种整类共享的）
        public override void SetStaticDefaults()
        {
            // TrailingMode：引擎要不要帮你记录历史位置
            //   0 = 只记录位置（oldPos）；2 = 位置+旋转+朝向；-1 = 完全不记录
            // 这里用 0：球体自己在自转（rotation += 0.2f），记录旋转会把拖尾拧成螺旋
            ProjectileID.Sets.TrailingMode[Type] = 0;

            // TrailCacheLength：记录多少个历史点，越大拖尾越长、越吃性能
            ProjectileID.Sets.TrailCacheLength[Type] = 12;
        }

        // VertexStrip：原版画拖尾的专用工具，把 oldPos 里的一串点缝成一条有宽度的三角形带
        // 用 static：多个弹幕共用一份；PrepareStrip 之后立刻 DrawTrail，同帧内是串行的，不会互相覆盖
        private static readonly VertexStrip TrailStrip = new VertexStrip();

        // 每个点的"切线方向"缓存，长度跟着 oldPos 走
        private static float[] TrailRotation = new float[0];

        // PreDraw：绘制前调用。返回 true = 让原版继续画本体；返回 false = 完全接管绘制
        public override bool PreDraw(ref Color lightColor)
        {
            Vector2[] oldPos = Projectile.oldPos;

            // 刚生成的第一帧还没有历史点，直接交给原版画
            if (oldPos.Length < 2 || oldPos[1] == Vector2.Zero)
                return true;

            // 自己算每一点的切线方向：用"当前点指向更旧一点"的方向，
            // 这样斜着飞的时候带子依然垂直于飞行方向，不会被拉歪
            if (TrailRotation.Length != oldPos.Length)
                TrailRotation = new float[oldPos.Length];

            for (int i = 0; i < oldPos.Length; i++)
            {
                Vector2 dir;
                if (i + 1 < oldPos.Length && oldPos[i + 1] != Vector2.Zero)
                    dir = oldPos[i] - oldPos[i + 1];   // 指向更旧的那一点
                else
                    dir = Projectile.velocity;         // 最后一个点没有下一个，用当前速度兜底

                TrailRotation[i] = dir.ToRotation();
            }

            // 切成"加法混合"：重叠处颜色相加变亮，原版所有发光弹幕都这么画
            Main.spriteBatch.End();
            Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Additive, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);

            TrailStrip.PrepareStrip(
                oldPos,             // 历史位置
                TrailRotation,      // 每一点的切线
                TrailColor,         // 每一点的颜色（回调函数）
                TrailWidth,         // 每一点的半宽（回调函数）
                -Main.screenPosition + Projectile.Size / 2f);   // 世界坐标 → 屏幕坐标

            TrailStrip.DrawTrail();

            // 立刻切回普通混合，否则本体和之后同屏的东西都会变成叠加发光
            Main.spriteBatch.End();
            Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);

            return true;
        }

        // progress：0 = 最新一点（弹幕当前位置），1 = 最旧一点
        private Color TrailColor(float progress)
        {
            // 白 → 暖金 渐变，再乘 (1 - progress) 让最旧的一端完全透明
            Color hot = Color.Lerp(Color.White, new Color(255, 215, 90), progress);
            return hot * (1f - progress);
        }

        // 返回的是"半宽"：写 22f 实际画出来是 44 像素宽
        private float TrailWidth(float progress)
        {
            return MathHelper.Lerp(22f, 0f, progress);
        }

        public override void AI()
        {

            //运动逻辑
            Projectile.ai[0]++;
            Lighting.AddLight(Projectile.Center,0.85f,0.8f,0.7f);       //自带光（三个数字分别代表红、绿、蓝的亮度，数值范围0~1，现在是略带金光的白光）
            if(Projectile.ai[0]<=30){
                //前0.5s无操作
            }
            /*
            简述下列代码逻辑：
            1.有目标情况：
                有目标时，先判断目标是否还有效（状态与范围），若有效则保持目标直接进入步骤3，无效则切换为无目标状态进入步骤2。
            2.无目标情况：
                提取所有NPC，依次检查NPC状态与距离，符合的可攻击敌对目标且在距离内的就记录为待追踪敌怪并记录其距离，若有别的符合敌怪距离更短则更替，依此定位最符合的敌怪。
            3.开始追踪敌怪：
                先创建方向单位向量,然后原速度与加速度向量相加；检查是否达到最大速度，如果达到则把当前速度转化为单位向量，再乘上最大速度值。
            储存目标方法：
                ai数组不会每帧还原，Main.npc数组储存的NPC在数组中的位置不会变（即前面的怪死了后面的位置也不会前移），于是用ai[1]储存位置序号，每帧更新后再把目标NPC的指针赋值给target
            */
            else{
                float MaxDistance=960;     //最大追踪半径960像素（60格）（计算用的是欧几里得距离）
                if(Projectile.ai[1]==0f){
                    Projectile.ai[1]=-1f;       //ai[1]初始值为0，转为-1定为无目标状态
                }
                NPC target=null;                //定义初始无目标的指针
                //1.有目标情况
                if(Projectile.ai[1]!=-1f){
                    NPC tempTarget=Main.npc[(int)Projectile.ai[1]];      //赋值临时目标，判断有效后再赋值给target
                    //判断存活、非友好生物、非无敌状态、在距离内
                    if(tempTarget.active && !tempTarget.friendly && !tempTarget.dontTakeDamage && Vector2.Distance(Projectile.Center,tempTarget.Center)<=MaxDistance){
                        target=tempTarget;
                    }else{
                        Projectile.ai[1]=-1f;
                    }
                }
                //2.无目标情况
                if(Projectile.ai[1]==-1f){
                    float tempDistance=MaxDistance;
                    for(int i=0;i<Main.maxNPCs;i++){
                        NPC tempNPC=Main.npc[i];
                        if(tempNPC.active && !tempNPC.friendly && !tempNPC.dontTakeDamage && Vector2.Distance(Projectile.Center,tempNPC.Center)<=tempDistance){
                            target=tempNPC;
                            Projectile.ai[1]=i;
                            tempDistance=Vector2.Distance(Projectile.Center,tempNPC.Center);
                        }
                    }
                }
                //3.开始追踪
                if(Projectile.ai[1]==-1f){
                    //没有目标，什么都不做保持原样
                }else{
                    Vector2 direction=target.Center - Projectile.Center;    //创建方向向量
                    direction.Normalize();     //化为单位向量
                    Projectile.velocity+=direction*4f;      //每帧矢量加速：4像素/帧
                    if(Projectile.velocity.Length()>=40f){
                        Projectile.velocity=Vector2.Normalize(Projectile.velocity)*40f;    //限制最大速度为40像素/帧
                    }
                }
            }
            Projectile.rotation+=0.2f;       //始终逆时针自转，约0.5s/圈
        }

        //射弹消失后逻辑
        public override void OnKill(int timeLeft)
        {
            //产生爆炸：
            Vector2 explosionCenter=Projectile.Center;
            float explosionRadius=96f;     //半径96像素，即6格
            for(int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc=Main.npc[i];
                Rectangle box = npc.Hitbox;
                Vector2 closest = new Vector2(
                    MathHelper.Clamp(explosionCenter.X, box.Left, box.Right),
                    MathHelper.Clamp(explosionCenter.Y, box.Top,  box.Bottom));     //获取敌怪碰撞箱离射弹中心最近点的坐标
                if(npc.active && !npc.friendly && !npc.dontTakeDamage && Vector2.Distance(explosionCenter, closest) <= explosionRadius)
                {
                    //攻击方向：怪在爆心右边就向左推，在左边就向右推（确保不会被反向击退）
                    //HitDirection 指攻击的朝向，也就是怪在攻击的哪一边
                    int hitDirection=explosionCenter.X>npc.Center.X?-1:1;

                    //规范写法：用原版的计算入口生成 HitInfo，而不是手动 new 再填字段。
                    //CalculateHitInfo 内部会走 GetIncomingStrikeModifiers，自动完成：
                    //  1. 减去目标防御；2. 乘上目标的击退抗性 knockBackResist；
                    //  3. 对 knockBackResist==0 的目标（如训练假人 NPCID.TargetDummy）自动禁用击退；
                    //  4. 触发其他 mod 的 ModifyIncomingHit 钩子。
                    //手动 new HitInfo 会跳过以上全部计算，所以才会出现"击退假人"这种反常效果。
                    NPC.HitInfo hitInfo=npc.CalculateHitInfo(
                        Projectile.damage,      //基础伤害，内部会减去目标防御
                        hitDirection,           //击退方向
                        crit:false,             //不暴击
                        knockBack:6f,           //期望击退强度，目标抗性为 0 时会被自动清零
                        damageType:DamageClass.Magic    //伤害类型，参与减伤/增伤的判定
                    );
                    npc.StrikeNPC(hitInfo);
                }
            }
            //产生四散的白色粒子效果：
            for(int i = 0; i < 30; i++)
            {
                float rad=Main.rand.NextFloat(MathHelper.TwoPi);
                Vector2 direction=rad.ToRotationVector2();//生成0~2pi的随机弧度再转为方向向量
                float speed=Main.rand.NextFloat(1f,6f);
                Vector2 velocity=direction*speed;       //生成3~12随机速度并附上方向向量
                int DustIndex = Dust.NewDust(
                    Projectile.Center,      //中心
                    20,20,                  //生成范围的宽高
                    DustID.SilverCoin,      //白色粒子
                    velocity.X,velocity.Y,  //方向速度
                    100,                    //透明度
                    default,                //颜色覆盖(例：Color.white，因为这里本来就是白色就写defualt不改)
                    0.8f                    //粒子大小
                );
                Dust dust=Main.dust[DustIndex];
                dust.noGravity=true;        //无重力
                dust.noLight=true;          //不影响环境光照
                dust.fadeIn=1.2f;           //粒子膨胀最大值，达到后渐隐消失
            }
        }
    }
}
