using System;
using System.Collections.Generic;
using Godot;

namespace HunDun
{
    public partial class CopyGameObject : Control
    {
        int? startSiblingIndex;
        Action<int, Node> onGetItemCallback;
        int showCount;
        List<Node> itemViewList = new List<Node>();
        private Node item;//要复制的物体
        private PackedScene prefab;//要复制的预制体
        public override void _EnterTree()
        {
            base._EnterTree();
            var path = GetMeta("item").As<NodePath>();
            if (!string.IsNullOrEmpty(path))
            {
                item = FindChild(path);
            }
            if (item == null)
            {
                prefab = GetMeta("item").As<PackedScene>();
            }
        }

        public override void _Ready()
        {
            base._Ready();
            if (item?.GetParent() == this)
            {
                this.startSiblingIndex = item.GetIndex();
            }
            item?.SetVisible(false);
        }

        public void InitListView(int totalCount, Action<int, Node> onGetItemCallback = null, int? startSiblingIndex = null)
        {
            //for (int i = 0; i < m_itemviewlist.Count; i++)
            //    Destroy(m_itemviewlist[i]);
            //m_itemviewlist.Clear();
            if (startSiblingIndex != null)
            {
                this.startSiblingIndex = startSiblingIndex;
                if (this.startSiblingIndex > GetChildCount())
                {
                    this.startSiblingIndex = GetChildCount() - 1;
                }
            }
            this.onGetItemCallback = onGetItemCallback;
            SetListItemCount(totalCount);
        }

        public void SetListItemCount(int totalCount, int? startSiblingIndex = null)
        {
            if (totalCount > 10) GD.PushError("total_count 不建议超过10个");
            if (item == null && prefab == null) GD.PushError("item is Null!!!");
            if (startSiblingIndex != null)
            {
                this.startSiblingIndex = startSiblingIndex;
                if (this.startSiblingIndex > GetChildCount())
                {
                    this.startSiblingIndex = this.GetChildCount() - 1;
                }
            }
            this.showCount = totalCount;
            var count = this.itemViewList.Count > totalCount ? this.itemViewList.Count : totalCount;
            for (int i = 0; i < count; i++)
            {
                if (i < this.itemViewList.Count && i < totalCount)
                {
                    this.itemViewList[i].SetVisible(true);
                    if (this.startSiblingIndex != null)
                    {
                        MoveChild(this.itemViewList[i], (int) this.startSiblingIndex + i);
                    }
                    this.onGetItemCallback?.Invoke(i, this.itemViewList[i]);
                }
                else if (i < totalCount)
                {
                    Node item;
                    if (this.item != null)
                    {
                        item= this.item.Duplicate();
                    }
                    else
                    {
                        item= this.prefab.Instantiate();
                    }
                    this.AddChild(item);
                    item.Name += i;
                    this.itemViewList.Add(item);
                    if (this.startSiblingIndex != null)
                    {
                        MoveChild(this.itemViewList[i], (int) this.startSiblingIndex + i);
                    }
                    item.SetVisible(true);
                    this.onGetItemCallback?.Invoke(i, item);
                }
                else if (i < this.itemViewList.Count)
                {
                    this.itemViewList[i].SetVisible(false);
                    if (this.startSiblingIndex != null)
                    {
                        MoveChild(this.itemViewList[i], (int) this.startSiblingIndex + i);
                    }
                }
            }
        }

        public void RefreshAllShownItem(int? startSiblingIndex = null)
        {
            if (startSiblingIndex != null)
            {
                this.startSiblingIndex = startSiblingIndex;
                if (this.startSiblingIndex > GetChildCount())
                {
                    this.startSiblingIndex = GetChildCount() - 1;
                }
            }
            for (int i = 0; i < showCount; i++)
            {
                onGetItemCallback?.Invoke(i, this.itemViewList[i]);
            }
        }

        public Node GetItemByIndex(int index)
        {
            return itemViewList[index];
        }

        public int GetListItemCount()
        {
            return showCount;
        }
        
        public void Clear()
        {
            for (int i = itemViewList.Count - 1; i >= 0; i--)
            {
                itemViewList[i].QueueFree();
            }
            itemViewList.Clear();
        }
    }
}
