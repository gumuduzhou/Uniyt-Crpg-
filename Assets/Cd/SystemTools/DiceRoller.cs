using System;

/// <summary>
/// 骰子工具 —— 游戏底层逻辑之一，放在 Cd/SystemTools/ 下。
/// 纯 C# 实现、不依赖 Unity，战斗 / 技能检定 / 对话检定等任何系统都能直接调用。
/// </summary>
public class DiceResult
{
    public string expression;   // 原始表达式，如 "2d6"
    public int[] rolls;         // 每一颗骰子掷出的点数
    public int total;           // 所有骰子点数之和（不含调整值）
}

public static class DiceRoller
{
    // 可替换的随机源；以后要做"可复现/存档种子"只改这里
    private static readonly Random rng = new Random();

    /// <summary>
    /// 按 "NdM" 表达式掷骰。例：Roll("2d6") → 掷 2 颗 6 面骰。
    /// 非法表达式（空、格式错、数量/面数 ≤ 0）→ 返回 total=0、rolls 空数组。
    /// </summary>
    public static DiceResult Roll(string expression)
    {
        var result = new DiceResult { expression = expression, rolls = new int[0], total = 0 };
        if (string.IsNullOrEmpty(expression)) return result;

        // 解析 NdM（大小写不敏感）
        var parts = expression.Trim().ToLower().Split('d');
        if (parts.Length != 2) return result;
        if (!int.TryParse(parts[0], out int count) || !int.TryParse(parts[1], out int sides))
            return result;
        if (count <= 0 || sides <= 0) return result;

        // 安全上限，避免手滑写 "9999d9999" 卡死
        count = Math.Min(count, 100);
        sides = Math.Min(sides, 1000);

        var rolls = new int[count];
        int sum = 0;
        for (int i = 0; i < count; i++)
        {
            rolls[i] = rng.Next(1, sides + 1);   // [1, sides] 含两端
            sum += rolls[i];
        }
        result.rolls = rolls;
        result.total = sum;
        return result;
    }
}
