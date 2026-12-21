using UnityEngine;

public enum GameStateType { Playing, EscMenu, Inventory, Dialogue }

public static class GameStateTransitions
{
    public static IGameplayState Create(GameStateType t) => t switch
    {
        GameStateType.Playing   => new PlayingState(),
        GameStateType.EscMenu   => new EscMenuState(),
        GameStateType.Inventory => new InventoryState(),
        GameStateType.Dialogue  => new DialogueState(),
        _ => null,
    };
}
