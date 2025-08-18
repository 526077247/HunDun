using Godot;

namespace HunDun
{
    public static class NodeHelper
    {
        public static void SetVisible(this Node node, bool visible)
        {
            if (node is CanvasItem item)
            {
                item.SetVisible(visible);
            }
            else if (node is Node3D node3D)
            {
                node3D.SetVisible(visible);
            }
        }
    }
}
