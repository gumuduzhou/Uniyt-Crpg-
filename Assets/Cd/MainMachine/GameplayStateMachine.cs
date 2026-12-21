using Unity.VisualScripting;
using UnityEngine;
/// <summary>
/// 这个是一个简单的游戏状态机接口，用于管理游戏中的不同状态。
/// </summary>
public interface IGameplayState 
{
    void Enter(GameplayStateMachine fsm); // 进入状态时调用的方法,GameplayStateMachine fsm参数用于传递状态机实例，以便状态可以与状态机进行交互
    void Exit(); // 离开状态时调用的方法
    void Update(); // 每帧调用的方法
}

public class GameplayStateMachine : MonoBehaviour
{
    public bool startFromSave =false; // 是否从存档开始游戏
    private IGameplayState currentState; // 当前的游戏状态
    void Start()
    {
        if (startFromSave)
            ChangeTo(GameStateType.Playing);   // 读档：直接进入游玩状态（带玩家控制）
        else
            ChangeTo(GameStateType.Dialogue);  // 新游戏：播开场（结束后回到 Playing 游玩状态）

    }
    void Update() => currentState?.Update(); // 每帧调用当前状态的Update方法

    public void ChangeTo(IGameplayState s)
    {
        currentState?.Exit(); // 如果当前状态不为空，则调用其Exit方法
        currentState = s; // 将当前状态设置为新的状态
        currentState?.Enter(this); // 调用新状态的Enter方法，并传递状态机实例
    }

    public void ChangeTo(GameStateType t) => ChangeTo(GameStateTransitions.Create(t)); // 根据状态类型创建新的状态，并切换到该状态


    public GameStateType CurrentType => currentState is IState s ? s.Type : default; // 获取当前状态的类型，如果当前状态实现了IState接口，则返回其类型，否则返回默认值

}
