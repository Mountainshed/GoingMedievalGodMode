namespace GoingMedievalGodMode.UI.Tabs
{
    internal interface ITab
    {
        string Title { get; }

        /// <summary>Called inside the window's scroll view (GUILayout context).</summary>
        void Draw();
    }

    /// <summary>Stand-in for tabs whose features land in later milestones.</summary>
    internal sealed class PlaceholderTab : ITab
    {
        private readonly string description;

        public PlaceholderTab(string title, string description)
        {
            Title = title;
            this.description = description;
        }

        public string Title { get; }

        public void Draw()
        {
            UnityEngine.GUILayout.Label(Title, Styles.SectionTitle);
            UnityEngine.GUILayout.Label(description, Styles.MutedLabel);
        }
    }
}
