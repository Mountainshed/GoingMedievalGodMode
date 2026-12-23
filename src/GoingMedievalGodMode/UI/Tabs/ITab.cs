namespace GoingMedievalGodMode.UI.Tabs
{
    internal interface ITab
    {
        string Title { get; }

        /// <summary>Called inside the window's scroll view (GUILayout context).</summary>
        void Draw();
    }
}
