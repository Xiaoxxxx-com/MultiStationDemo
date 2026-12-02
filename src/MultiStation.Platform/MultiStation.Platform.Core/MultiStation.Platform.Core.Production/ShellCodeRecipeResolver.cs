namespace MultiStation.Platform.Core.Production;

/// <summary>
/// 按壳体码识别产品配方：壳体码的固定位置为产品标识段，
/// 标识段与规则表（默认 TEG91011 → NP12、TEG17711 → NP13）比对后得到配方名称。
/// 起始位置、标识长度与映射内容都可通过 SWConfig\shell-code-rules.json 或界面修改。
/// </summary>
public static class ShellCodeRecipeResolver
{
    /// <summary>当前生效的壳体码规则。</summary>
    public static ShellCodeRules Rules => ShellCodeRules.Current;

    /// <summary>返回壳体码对应的配方名称；壳体码为空、长度不足或标识段未知时返回 null。</summary>
    public static string? ResolveRecipeName(string? shellCode) => ShellCodeRules.Current.Resolve(shellCode);
}
