// Agent helper: runs the KU build steps in the open editor.
public static class Run
{
    public static string Dressed() { KU.EditorTools.KUCampusDresser.Build(); return "dressed ok"; }
    public static string Game() => KU.EditorTools.KUGameBuilder.Build();
}
