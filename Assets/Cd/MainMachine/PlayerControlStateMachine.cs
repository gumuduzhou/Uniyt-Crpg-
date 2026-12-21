using UnityEngine;

/// <summary>
/// 玩家角色控制状态机的状态类型。
/// 同时它也是"动画状态"的标识：Idle / Move 直接对应你 Animator 里的参数值。
/// </summary>
public enum PlayerStateType { idle, move }

/// <summary>
/// 角色当前朝向（公用记录，运行中实时刷新）。
/// 与"左右翻转"对应：Left = 朝左（沿 Y 轴旋转 180°），Right = 朝右（默认朝向）。
/// </summary>
public enum FacingDir { Right, Left }

/// <summary>
/// 玩家控制状态机的单个状态接口。
/// 和主状态机的 IGameplayState 同构（Enter / Exit / Update），
/// 区别只是这里传的是 PlayerStateMachine 自身，而不是主状态机。
/// </summary>
public interface IPlayerState
{
    PlayerStateType Type { get; }          // 当前状态类型（同时用作动画状态标识）
    void Enter(PlayerStateMachine fsm);    // 进入状态
    void Exit();                           // 离开状态
    void Update();                         // 每帧（由 PlayingState 在主状态机里驱动）
}

/// <summary>
/// 输入源抽象：把"玩家有没有移动输入"从具体输入方案里解耦出来。
///
/// 现在用 StubPlayerInputSource（永远返回"没有输入"），保证框架阶段编译通过、
/// 状态机不会乱跳。等你接新输入系统（UnityEngine.InputSystem）时，写一个实现这个
/// 接口的类即可，例如读 PlayerInput 的 move Action 的 Vector2，再判断长度是否 > 0。
/// </summary>
public interface IPlayerInputSource
{
    bool HasMoveInput { get; }      // 当前是否有"移动"输入（摇杆 / 方向键 / WASD 等）
    Vector2 MoveDirection { get; }  // 归一化的移动方向（先留着，move 状态具体怎么动以后再用）
    void Disable();                 // 离开游玩状态时关闭输入，避免资产泄漏
}

/// <summary>
/// 占位输入源：没有任何输入。框架阶段用。
/// </summary>
public class StubPlayerInputSource : IPlayerInputSource
{
    public bool HasMoveInput => false;
    public Vector2 MoveDirection => Vector2.zero;
    public void Disable() { }
}

/// <summary>
/// 动画桥接抽象：状态机只负责"决定当前该播哪个动画状态"，
/// 真正去驱动 Animator / 改动画参数的是实现这个接口的对象。
///
/// 现在用 NullPlayerAnimator（什么都不做）。等你把角色 prefab + Animator 做好后，
/// 写一个小类把 Animator 包一层实现它（内部调用 animator.SetFloat/SetTrigger 之类）。
/// </summary>
public interface IPlayerAnimator
{
    void SetState(PlayerStateType state);
}

/// <summary>
/// 占位动画桥接：什么都不做。等你接好角色 Animator 后再替换。
/// </summary>
public class NullPlayerAnimator : IPlayerAnimator
{
    public void SetState(PlayerStateType state) { }
}

/// <summary>
/// 玩家角色控制状态机。
/// 只在主状态机处于 PlayingState（即 GameStateType.Playing 游玩状态）时，由 PlayingState 每帧驱动。
///
/// 它本身是个纯 C# 类，不挂场景（跟现有 DialogueMachine 的写法一致），方便测试。
/// </summary>
public class PlayerStateMachine
{
    private IPlayerState currentState;

    public IPlayerInputSource Input { get; }   // 输入源（以后换成新输入系统实现）
    public IPlayerAnimator Animator { get; }   // 动画桥接（以后换成真实 Animator）
    public Transform PlayerTransform { get; }  // 要移动的角色（在 PlayingState 里塞进来）

    /// <summary>
    /// 角色当前朝向的公用记录（运行中实时保存）。
    /// 默认朝右；Move 状态里按输入方向更新；Idle 状态保持上一次的值。
    /// 任何外部系统想读"角色正朝左还是朝右"，直接读这一个字段即可。
    /// </summary>
    public FacingDir Facing { get; private set; } = FacingDir.Right;

    /// <summary>方便判断的只读属性：true = 朝右。</summary>
    public bool IsFacingRight => Facing == FacingDir.Right;

    public PlayerStateMachine(IPlayerInputSource input, IPlayerAnimator animator, Transform playerTransform)
    {
        Input = input;
        Animator = animator;
        PlayerTransform = playerTransform;
    }

    /// <summary>
    /// 设置角色朝向，并立刻在 Y 轴上做 180° 翻转（朝左=翻转，朝右=回正）。
    /// 朝向没变就不重复翻转，省一次写入。
    /// </summary>
    public void SetFacing(FacingDir dir)
    {
        if (Facing == dir) return;
        Facing = dir;
        if (PlayerTransform != null)
            PlayerTransform.localRotation = Quaternion.Euler(0f, dir == FacingDir.Left ? 180f : 0f, 0f);
    }

    /// <summary>切换玩家控制状态：先 Exit 旧的，再 Enter 新的。</summary>
    public void ChangeTo(IPlayerState s)
    {
        currentState?.Exit();
        currentState = s;
        currentState?.Enter(this);
    }

    /// <summary>每帧驱动当前状态（由主状态机的 PlayingState.Update 调用）。</summary>
    public void Update() => currentState?.Update();

    /// <summary>当前玩家状态类型（同时就是当前动画状态），方便调试 / 外部读取。</summary>
    public PlayerStateType CurrentType => currentState?.Type ?? PlayerStateType.idle;
}
