using UnityEngine;

/// <summary>
/// 玩家默认状态：没有任何输入时处于 Idle。
/// 进入时把动画状态设为 idle；每帧检查是否有移动输入，有就切到 Move。
/// 因为移动是在 Move 状态里"按帧改位置"做的、不累积速度，所以回到 Idle 后角色自然就停了。
/// </summary>
public class PlayerIdleState : IPlayerState
{
    private PlayerStateMachine fsm;

    public PlayerStateType Type => PlayerStateType.idle;

    public void Enter(PlayerStateMachine fsm)
    {
        this.fsm = fsm;
        fsm.Animator.SetState(PlayerStateType.idle);   // 动画变量 -> "idle"
        // 以后这里可以：把角色速度清零、播放呼吸/待机动画等
    }

    public void Update()
    {
        // 有移动输入 -> 进入 Move 状态
        if (fsm.Input.HasMoveInput)
            fsm.ChangeTo(new PlayerMoveState());
    }

    public void Exit() { }
}

/// <summary>
/// 玩家移动状态：有移动输入时处于 Move。
/// 进入时把动画状态设为 move；每帧按 WASD 方向平移角色，松开输入就回到 Idle。
/// </summary>
public class PlayerMoveState : IPlayerState
{
    private PlayerStateMachine fsm;

    // 移动速度：每秒 4 个世界单位。想改快慢改这里（或以后从别处传进来）。
    public float moveSpeed = 4f;

    public PlayerStateType Type => PlayerStateType.move;

    public void Enter(PlayerStateMachine fsm)
    {
        this.fsm = fsm;
        fsm.Animator.SetState(PlayerStateType.move);   // 动画变量 -> "move"
    }

    public void Update()
    {
        // 每帧读取 WASD 方向，按 moveSpeed 平移角色（只动 X / Z 轴，Y 不动）
        Vector2 dir = fsm.Input.MoveDirection;
        if (fsm.PlayerTransform != null)
        {
            // Vector2 的 x -> 世界 X 轴（左右），y -> 世界 Z 轴（前后）
            Vector3 step = new Vector3(dir.x, 0f, dir.y) * moveSpeed * Time.deltaTime;
            fsm.PlayerTransform.position += step;
        }

        // 实时记录朝向：水平分量决定朝左/朝右（A/← 朝左，D/→ 朝右），并做 Y 轴翻转
        if (Mathf.Abs(dir.x) > 1e-4f)
            fsm.SetFacing(dir.x < 0f ? FacingDir.Left : FacingDir.Right);

        // 松开所有移动键 -> 回到 Idle（朝向记录 Facing 保留，不会复位）
        if (!fsm.Input.HasMoveInput)
            fsm.ChangeTo(new PlayerIdleState());
    }

    public void Exit() { }
}
