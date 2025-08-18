using Godot;

namespace HunDun
{
    //sorting layer名字配置
    public static class SortingLayerNames
    {
        public const string Default = "Default";
        public const string Map = "Map";
        public const string Scene = "Scene";
        public const string Character = "Character";
        public const string UI = "UI";
    }

    public class UILayer : IManager<UILayerNames, Control>
    {
        public UILayerNames Name { get; private set; }
        public Control Control { get; private set; }

        public void Init(UILayerNames layer, Control node)
        {
            this.Name = layer;
            this.Control = node;
            // PanelContainer.Anchor

        }

        public void Destroy()
        {
            this.Control = null;
        }
    }
}