using UnityEngine;
using System.Collections.Generic;
using UnityEngine.UI;
using System;

public abstract class DialogueUI : MonoBehaviour
{
    public abstract void ShowLine(string speaker, string text);
    public abstract void ShowChoices(List<ChoiceData> choices,Action<ChoiceData> onPick);
    public abstract void ShowContinue(Action onContinue);
    // ★ 骰子检定展示契约：UI 负责掷骰+展示结果，并通过 onResolved 回报成败；分流逻辑由调用方决定
    public abstract void ShowCheck(string diceExpr, int adjust, int dc, Action<bool> onResolved);
    public abstract void Hide();
}
