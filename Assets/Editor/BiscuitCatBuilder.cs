using UnityEditor;

public static class BiscuitCatBuilder
{
    [MenuItem("Meow Kitchen/Biscuit · Build cat prefab")]
    public static void Build() => CatAnimationBinder.Build();
}
