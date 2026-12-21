using UnityEngine;
using System.Collections.Generic;

public class DialogueMachine
{
    private DialogueData data;
    // ★ 关键改动：节点类，不是顶层数据类
    private Dictionary<string, DialogueDate> nodeMap;
    private string currentId;
    private DialogueUI ui;

    public DialogueMachine(DialogueUI ui) { this.ui = ui; }
    public System.Action onEnd;

    public void Load(DialogueData d)
    {
        data = d;
        // ★ 同步改
        nodeMap = new Dictionary<string, DialogueDate>();
        foreach (var e in data.nodes) nodeMap[e.id] = e.node;
        GoTo(data.start);
    }

    private void PresentCurrent()
    {
        var node = nodeMap[currentId];

        // ★ 骰子检定节点：先播叙事台词，播完由 UI 掷骰并展示结果，再按成败跳转
        if (node.isCheck && !string.IsNullOrEmpty(node.dice))
        {
            ui.ShowLine(node.speaker, node.text);
            ui.ShowContinue(() => ui.ShowCheck(
                node.dice, node.adjust, node.dc,
                success => GoTo(success ? node.successNext : node.failNext)));
            return;
        }

        if (node.choices != null && node.choices.Count > 0)
        {
            ui.ShowLine(node.speaker, node.text);
            ui.ShowChoices(node.choices, OnChoose);
        }
        else
        {
            ui.ShowLine(node.speaker, node.text);
            ui.ShowContinue(Advance);
        }
    }

    public void Advance()
    {
        var node = nodeMap[currentId];
        if (node.branch != null && node.branch.Count > 0)
        {
            foreach (var b in node.branch)
                if (Eval(b.condition)) { GoTo(b.next); return; }
        }
        if (!string.IsNullOrEmpty(node.next)) GoTo(node.next);
        else { ui.Hide(); onEnd?.Invoke(); }
    }

    private void OnChoose(ChoiceData choice)
    {
        if (!string.IsNullOrEmpty(choice.variable))
            StoryFlags.Set(choice.variable, choice.variableValue);
        GoTo(choice.next);
    }

    private void GoTo(string id)
    {
        if (string.IsNullOrEmpty(id)) { ui.Hide(); onEnd?.Invoke(); return; }
        currentId = id;
        PresentCurrent();
    }

    private bool Eval(string condition)
    {
        var parts = condition.Split(new[] { "==" }, System.StringSplitOptions.None);
        if (parts.Length != 2) return false;
        string key = parts[0].Trim();
        bool val = parts[1].Trim() == "true";
        return StoryFlags.Get(key) == val;
    }
}