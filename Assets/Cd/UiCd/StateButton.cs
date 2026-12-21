using UnityEngine;
using UnityEngine.UI;

public class StateButton : MonoBehaviour
{
    [SerializeField] private GameplayStateMachine fsm;   // 拖入状态机物体
    [SerializeField] private GameStateType targetState;  // 点完切换到哪个状态
    [SerializeField] private Button button;

    void Start()
    {
        button.onClick.AddListener(OnClick);
    }

    void OnClick()
    {
        fsm.ChangeTo(targetState);   // 一行搞定，枚举在 Inspector 里配
    }
}
