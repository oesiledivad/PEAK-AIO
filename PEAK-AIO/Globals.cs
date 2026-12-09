using System.Collections.Generic;

// UI state shared between the menu and Utilities.
public static class Globals
{
    public enum LoadState { NotLoaded, Loading, Loaded }

    // Inventory
    public static List<Item> items = new List<Item>();
    public static List<string> itemNames = new List<string>();
    public static List<int> itemIconKeys = new List<int>();
    public static volatile LoadState itemsState = LoadState.NotLoaded;
    public static int[] selectedItems = new int[] { -1, -1, -1 };
    public static string[] itemSearchBuffers = new string[] { "", "", "" };

    // Lobby
    public static Character selectedPlayer;
    public static bool excludeSelfFromKillAll = true;

    // Teleport
    public static float teleportX;
    public static float teleportY;
    public static float teleportZ;

    // World
    public static Luggage selectedLuggage;
}
