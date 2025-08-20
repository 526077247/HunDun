using System.Collections.Generic;
using Godot;

namespace HunDun
{

    public partial class UIManager
    {
        public Vector2 Resolution { get; private set; }
        
        private Dictionary<UILayerNames, UILayer> layers;//所有可用的层级
        private Node node;

        #region override
        
        private void InitLayer()
        {
            Instance = this;
            Log.Info("UILayersComponent Awake");
            var UIRootPath = "Global/UI";
            this.node = HunDun.Init.Instance.GetNode(UIRootPath);
            this.Resolution = new Vector2(Define.DesignScreenWidth, Define.DesignScreenHeight);//分辨率
            this.layers = new Dictionary<UILayerNames, UILayer>();
            
            for (int i = 0; i<(int)UILayerNames.Max; i++)
            {
                var layer = (UILayerNames)i;
                var go = new Control();
                go.Name = layer.ToString();
                go.SetAnchor(Side.Left,0);
                go.SetAnchor(Side.Top,0);
                go.SetAnchor(Side.Bottom, 1);
                go.SetAnchor(Side.Right, 1);
                go.MouseFilter = Control.MouseFilterEnum.Ignore;
                node.AddChild(go);
                UILayer newLayer =
                    ManagerProvider.RegisterManager<UILayer, UILayerNames, Control>(layer, go, layer.ToString());
                this.layers[layer] = newLayer;
                windowStack[layer] = new LinkedList<string>();
            }
        }

        private void DestroyLayer()
        {
            foreach (var item in this.layers)
            {
                var obj = item.Value.Control;
                obj.QueueFree();
            }
            this.layers.Clear();
            this.layers = null;
            Log.Info("UILayersComponent Dispose");
        }

        #endregion

        public UILayer GetLayer(UILayerNames layer)
        {
            if (layers.TryGetValue(layer, out var res))
            {
                return res;
            }

            return null;
        }
    }
}