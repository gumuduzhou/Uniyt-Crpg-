using UnityEngine;

/// <summary>
/// NPC 自动行走控制器（基础"继承脚本"）。
///
/// 用法：
///   1) 直接挂到 NPC 的 GameObject 上，在 Inspector 填好路点(waypoints)就能自动巡逻；
///   2) 想做特殊 NPC，就写一个类继承它、只改几个数值（见文件底部示例），不用重写逻辑。
///
/// 行为（与玩家控制不同：NPC 没有输入，完全自动）：
///   朝当前路点移动 -> 到达 -> 等待 1~2 秒 -> 继续走向下一个路点（默认往返 PingPong）。
///
/// 所有"数值"都集中在本脚本的字段里，方便撰写 / 在 Inspector 调。
/// </summary>
public class NpcController : MonoBehaviour
{
    // ===== 可撰写的数值（都在一个脚本里，Inspector 也能改）=====

    [Header("移动")]
    [Tooltip("移动速度（单位/秒）。玩家默认 4，NPC 一般更慢，这里给 2。")]
    [SerializeField] protected float moveSpeed = 2f;

    [Header("到达后等待")]
    [Tooltip("到达路点后最短等待时间（秒）。")]
    [SerializeField] protected float waitMin = 1f;
    [Tooltip("到达路点后最长等待时间（秒）。每次随机落在 [waitMin, waitMax] 之间，即 1~2 秒。")]
    [SerializeField] protected float waitMax = 2f;

    [Header("路点")]
    [Tooltip("巡逻路点（Transform 数组）。为空则 NPC 原地不动。可以是空子物体当路标用。")]
    [SerializeField] protected Transform[] waypoints;
    [Tooltip("循环方式：PingPong=走到头往回走；Loop=到末尾从头循环。")]
    [SerializeField] protected LoopMode loopMode = LoopMode.PingPong;
    [Tooltip("判定'到达'的距离阈值（单位）。小于它就认为到了。")]
    [SerializeField] protected float arriveThreshold = 0.1f;

    [Header("朝向")]
    [Tooltip("移动时是否沿 Y 轴翻转朝向（和玩家一样：往左走就朝左、往右走就朝右）。")]
    [SerializeField] protected bool flipFacing = true;

    [Header("玩家靠近停止")]
    [Tooltip("勾选：用碰撞体(Is Trigger)识别到标签为 Player 的物体时，NPC 停止移动。")]
    [SerializeField] protected bool stopWhenPlayerNear = true;
    [Tooltip("停下等待玩家的时长（秒），公开可调：玩家进范围后 NPC 停下，等待你有没有事。")]
    [SerializeField] protected float stopDuration = 2f;
    [Tooltip("走开后的冷却时长（秒），公开可调：NPC 走开后这段时间内碰撞检测保持关闭，倒计时结束才重新允许触发，避免一走就被附近玩家拉停。")]
    [SerializeField] protected float detectCooldown = 2f;
    [Tooltip("被认为\"玩家\"的标签名。玩家 GameObject 的 Tag 要和它一致（默认 Player）。")]
    [SerializeField] protected string playerTag = "Player";

    [Header("动画")]
    [Tooltip("角色身上的 Animator（含 idle/move 两个小写 bool 参数）。留空会自动在自身及子物体里找。")]
    [SerializeField] protected Animator animator;
    protected AnimatorPlayerAnimator animBridge;   // 复用玩家的动画桥接：NPC 与玩家是同一套 idle/move 逻辑

    /// <summary>路点循环方式。</summary>
    public enum LoopMode { PingPong, Loop }

    // ===== 内部状态（运行时）=====
    protected enum NpcState { Moving, Waiting, Stopped }
    protected NpcState state = NpcState.Moving;
    protected int targetIndex = 0;     // 当前目标路点下标
    protected int direction = 1;       // PingPong 用的前进方向（1 正 / -1 反）
    protected float waitTimer = 0f;    // 剩余等待秒数
    protected bool canDetect = true;   // 玩家靠近检测的总开关：识别到玩家后关闭，走开并冷却(detectCooldown)结束才重新开启
    protected bool inCooldown = false;  // 走开后的冷却中标记：冷却期间碰撞检测保持关闭
    protected float cooldownTimer = 0f; // 走开后的冷却剩余秒数

    protected virtual void Update()
    {
        if (waypoints == null || waypoints.Length == 0) return;  // 没路点就不动

        // 走开后的冷却：期间碰撞检测保持关闭，倒计时结束才重新开启（canDetect=true）
        if (inCooldown)
        {
            cooldownTimer -= Time.deltaTime;
            if (cooldownTimer <= 0f) { inCooldown = false; canDetect = true; }
        }

        if (state == NpcState.Moving)        UpdateMoving();
        else if (state == NpcState.Waiting)  UpdateWaiting();
        else                                 UpdateStopped();   // Stopped：玩家附近，暂停倒计时
    }

    /// <summary>初始化动画桥接，并设置起步动画状态（有路点=move，无路点=idle）。</summary>
    protected virtual void Start()
    {
        if (animator == null)
            animator = GetComponentInChildren<Animator>();   // 允许 Animator 挂在子物体（精灵节点）上
        if (animator != null)
            animBridge = new AnimatorPlayerAnimator(animator);
        else
            Debug.LogWarning($"[{name}] 没找到 Animator 组件，NPC 不会播动画。检查是否挂了带 idle/move 参数的 Animator Controller。");

        // 起步：有路点就开始走(move)，没路点就待机(idle)
        animBridge?.SetState((waypoints != null && waypoints.Length > 0) ? PlayerStateType.move : PlayerStateType.idle);
    }

    /// <summary>朝目标路点平移；到达则进入等待。</summary>
    protected virtual void UpdateMoving()
    {
        Transform target = waypoints[targetIndex];
        Vector3 toTarget = target.position - transform.position;
        toTarget.y = 0f;                       // 只在 XZ 平面移动，Y 不动
        float dist = toTarget.magnitude;

        if (dist <= arriveThreshold)           // 到达
        {
            transform.position = new Vector3(target.position.x, transform.position.y, target.position.z);
            EnterWait();
            return;
        }

        // 按 moveSpeed 朝目标走一步（限制步长，避免最后一下过冲）
        Vector3 step = toTarget.normalized * moveSpeed * Time.deltaTime;
        if (step.magnitude > dist) step = toTarget;
        transform.position += step;

        // Y 轴翻转朝向：根据水平方向决定朝左/朝右
        if (flipFacing && Mathf.Abs(toTarget.x) > 1e-4f)
            transform.localRotation = Quaternion.Euler(0f, toTarget.x < 0f ? 180f : 0f, 0f);
    }

    /// <summary>等待倒计时；归零就走向下一个路点。</summary>
    protected virtual void UpdateWaiting()
    {
        waitTimer -= Time.deltaTime;
        if (waitTimer <= 0f) AdvanceToNext();
    }

    /// <summary>进入"等待"状态，并随机取 1~2 秒。</summary>
    protected virtual void EnterWait()
    {
        state = NpcState.Waiting;
        waitTimer = Random.Range(waitMin, waitMax);
        animBridge?.SetState(PlayerStateType.idle);   // 等待 = 待机动画
    }

    /// <summary>玩家附近停止状态：倒计时 stopDuration 后返回 Move 走开，并进入冷却（检测仍关闭）。</summary>
    protected virtual void UpdateStopped()
    {
        waitTimer -= Time.deltaTime;
        if (waitTimer <= 0f)
        {
            state = NpcState.Moving;                       // 长时间没交互 -> 走开
            animBridge?.SetState(PlayerStateType.move);     // 恢复移动动画
            inCooldown = true;                              // ★ 进入冷却：走开期间检测仍关闭
            cooldownTimer = detectCooldown;                // ★ 冷却计时（公开变量）
            // 注意：canDetect 此时仍=false，要等冷却结束才在 Update 里重新打开
        }
    }

    /// <summary>
    /// 触发器回调：你给 NPC 加的 Box Collider(Is Trigger) 检测到"玩家"时调用。
    /// 识别到标签为 playerTag 的物体 -> 切到 Stopped，停 stopDuration 秒后回 Move 走开，
    /// 走开后还要再冷却 detectCooldown 秒才重新允许检测（期间玩家在附近也不会再被拉停）。
    /// 注意：触发器要生效，NPC 或玩家至少有一个带了 Rigidbody（可设 IsKinematic），
    ///       且玩家身上有 Collider、Tag 设为 playerTag（默认 "Player"）。
    /// </summary>
    protected virtual void OnTriggerEnter(Collider other) => TryReactToPlayer(other);
    protected virtual void OnTriggerStay(Collider other)  => TryReactToPlayer(other);  // 玩家持续贴着也能在冷却后再次触发

    /// <summary>
    /// 玩家进入/停留范围内时调用。只有当检测开关 canDetect 开启时才响应，
    /// 响应后立刻关闭开关并计时 stopDuration：做出"玩家进范围 -> 停下等你有没有事 ->
    /// 长时间没交互 -> 我走开"的感觉；时间到才重新打开开关，下次玩家再靠近才会再触发。
    /// </summary>
    protected virtual void TryReactToPlayer(Collider other)
    {
        if (!stopWhenPlayerNear || !canDetect) return;   // 关掉了就不响应（冷却中）
        if (!other.CompareTag(playerTag)) return;         // 只认 Player 标签

        canDetect = false;                                // ★ 识别到 -> 关闭检测功能
        state = NpcState.Stopped;
        waitTimer = stopDuration;                         // ★ 开始计时（公开变量时间）
        animBridge?.SetState(PlayerStateType.idle);       // 停下 = 待机
    }

    /// <summary>按循环方式选下一个目标路点，切回移动状态。</summary>
    protected virtual void AdvanceToNext()
    {
        animBridge?.SetState(PlayerStateType.move);   // 继续走 = 移动动画
        if (loopMode == LoopMode.PingPong && waypoints.Length > 1)
        {
            targetIndex += direction;
            if (targetIndex >= waypoints.Length)      // 走到头 -> 掉头
            {
                targetIndex = waypoints.Length - 2;
                direction = -1;
            }
            else if (targetIndex < 0)                 // 走回头 -> 再掉头
            {
                targetIndex = 1;
                direction = 1;
            }
        }
        else
        {
            targetIndex = (targetIndex + 1) % waypoints.Length;   // 循环
        }
        state = NpcState.Moving;
    }
}

/* ============================================================
 * 继承示例（你写具体 NPC 时照抄，只改数值，逻辑不用动）：
 *
 *   using UnityEngine;
 *   public class PatrolGuard : NpcController
 *   {
 *       // 只要把基类那些 protected 字段在子类里重新给默认值即可：
 *       // （Inspector 里也能直接改，这里演示"写死在继承脚本里"的用法）
 *       protected override void Awake()
 *       {
 *           moveSpeed = 3f;     // 巡逻兵比默认 NPC 快一点
 *           waitMin   = 0.5f;   // 停留更短
 *           waitMax   = 1f;
 *           loopMode  = LoopMode.Loop;
 *       }
 *       // 注意：若要重写 Start，必须调用 base.Start()，否则动画桥接不会初始化。
 *   }
 * ============================================================ */
