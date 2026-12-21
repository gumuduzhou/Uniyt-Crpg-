using UnityEngine;


public interface IState
{
    GameStateType Type { get; } // 状态类型
}

/// <summary>
/// 主状态机的"游玩"状态（Playing）。
/// 这就是游戏的正常进行状态：世界可见、玩家可控。
/// 只有当主状态机停在这里时，玩家控制状态机（PlayerControlStateMachine）才会每帧被驱动。
/// 一旦切到 EscMenu / Inventory / Dialogue，PlayingState.Exit 会把玩家状态机置空，
/// 主状态机也就不再驱动它——人物控制自然停了。
/// </summary>
public class PlayingState : IGameplayState, IState
{
    private PlayerStateMachine playerFsm;

    public GameStateType Type => GameStateType.Playing;

    public void Enter(GameplayStateMachine fsm)
    {
        UIManager.Instance.ShowOnly(GameStateType.Playing);   // 显示游戏世界 UI

        // 找场景里名叫 "Player" 的角色 GameObject（把你的角色对象命名为 Player 即可）
        Transform player = GameObject.Find("Player")?.transform;
        if (player == null)
            Debug.LogWarning("[PlayingState] 场景里没找到名为 \"Player\" 的角色对象，移动不会生效。把角色 GameObject 命名为 Player。");

        // 输入源：新输入系统（WASD）；动画桥接：角色身上的 Animator（idle/move 两个 bool 参数）
        IPlayerAnimator anim;
        var unityAnimator = player != null ? player.GetComponentInChildren<Animator>() : null;
        if (unityAnimator != null)
        {
            anim = new AnimatorPlayerAnimator(unityAnimator);
        }
        else
        {
            // 没找到 Animator 就用占位（状态机照常跑，只是没有动画），并提示一次
            anim = new NullPlayerAnimator();
            Debug.LogWarning("[PlayingState] Player 身上（含子物体）没找到 Animator 组件，动画不会播放。检查角色是否挂了带 idle/move 参数的 Animator Controller。");
        }

        playerFsm = new PlayerStateMachine(new NewInputPlayerSource(), anim, player);
        playerFsm.ChangeTo(new PlayerIdleState());
    }

    public void Update() => playerFsm?.Update();   // 每帧驱动玩家控制状态机

    public void Exit()
    {
        playerFsm?.Input.Disable();   // 离开游玩状态 -> 关掉 WASD 输入
        playerFsm = null;             // 停止驱动
    }

    /// <summary>外部（以后接输入/动画时）可拿到玩家控制状态机。</summary>
    public PlayerStateMachine ControlFsm => playerFsm;
}

public class EscMenuState : IGameplayState, IState
{
    public GameStateType Type => GameStateType.EscMenu;
    public void Enter(GameplayStateMachine fsm) => UIManager.Instance.ShowOnly(GameStateType.EscMenu);
    public void Update() { }
    public void Exit() { }
}

public class InventoryState : IGameplayState, IState
{
    public GameStateType Type => GameStateType.Inventory;
    public void Enter(GameplayStateMachine fsm) => UIManager.Instance.ShowOnly(GameStateType.Inventory);
    public void Update() { }
    public void Exit() { }
}

public class DialogueState : IGameplayState, IState
{
    private DialogueMachine dm;
    private DialogueUI ui;

    public GameStateType Type => GameStateType.Dialogue;

    public void Enter(GameplayStateMachine fsm)
    {
        UIManager.Instance.ShowOnly(GameStateType.Dialogue);
        var ctrl = GameObject.FindObjectOfType<DialogueController>();
        var data = ctrl.GetData();                                   // 读"拖进来的"json
        var ui = ctrl.ui ?? GameObject.FindObjectOfType<DialogueUI>();
        var dm = new DialogueMachine(ui);
        // ★ 播到 end：先停顿约 3 秒（最后一句停留），再把 UiSpeak 反向滑回右侧，最后才切回 Playing 结束对话
        dm.onEnd = () => UIManager.Instance.PlayEndSequence(() => fsm.ChangeTo(GameStateType.Playing));

        // ★ 等 UiSpeak 滑入动画彻底停稳后，再开始播第一句文字；
        //    若没有滑入（比如 Inspector 关掉了），则直接开始。
        if (UIManager.Instance != null && UIManager.Instance.IsSliding)
            UIManager.Instance.OnSlideInComplete += () => dm.Load(data);
        else
            dm.Load(data);
    }

    public void Update() { } // 对话靠按钮事件推进，不用每帧跑
    public void Exit() { }
}
