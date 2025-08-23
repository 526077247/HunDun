using System;
using System.Collections.Generic;
using Godot;


namespace SuperScrollView
{
    public class GridItemPool
    {
        PackedScene mPrefabObj;
        Control mChildObj;
        string mPrefabName;
        int mInitCreateCount = 1;
        List<LoopGridViewItem> mTmpPooledItemList = new List<LoopGridViewItem>();
        List<LoopGridViewItem> mPooledItemList = new List<LoopGridViewItem>();
        static int mCurItemIdCount = 0;
        Control mItemParent = null;
        public GridItemPool()
        {

        }
        public void Init(PackedScene prefabObj, int createCount, Control parent)
        {
            mPrefabObj = prefabObj;
            mPrefabName = mPrefabObj.GetName();
            mInitCreateCount = createCount;
            mItemParent = parent;
            for (int i = 0; i < mInitCreateCount; ++i)
            {
                LoopGridViewItem tViewItem = CreateItem();
                RecycleItemReal(tViewItem);
            }
        }
        public void Init(Control nodeObj, int createCount, Control parent)
        {
            mChildObj = nodeObj;
            mPrefabName = nodeObj.Name;
            mInitCreateCount = createCount;
            mItemParent = parent;
            mChildObj.SetVisible(false);
            for (int i = 0; i < mInitCreateCount; ++i)
            {
                LoopGridViewItem tViewItem = CreateItem();
                RecycleItemReal(tViewItem);
            }
        }
        public void ClearPool()
        {
            mCurItemIdCount = 0;
            DestroyAllItem();
        }
        public void CleanUp(Action<Control> beforeDestroy)
        {
            int count = mPooledItemList.Count;
            for (int i = 0; i < count; ++i)
            {
                beforeDestroy?.Invoke(mPooledItemList[i]);
                mPooledItemList[i].QueueFree();
            }
            mPooledItemList.Clear();
        }
        public LoopGridViewItem GetItem(int? index = null)
        {
            mCurItemIdCount++;
            LoopGridViewItem tItem = null;
            if (mTmpPooledItemList.Count > 0)
            {
                if (index != null)
                {
                    for (int i = 0; i < mTmpPooledItemList.Count; i++)
                    {
                        if (mTmpPooledItemList[i].ItemIndex == index)
                        {
                            tItem = mTmpPooledItemList[i];
                            mTmpPooledItemList.RemoveAt(i);
                            tItem.SetVisible(true);
                            break;
                        }
                    }
                }

                if (tItem == null)
                {
                    int count = mTmpPooledItemList.Count;
                    tItem = mTmpPooledItemList[count - 1];
                    mTmpPooledItemList.RemoveAt(count - 1);
                    tItem.SetVisible(true);
                }
            }
            else
            {
                int count = mPooledItemList.Count;
                if (count == 0)
                {
                    tItem = CreateItem();
                }
                else
                {
                    tItem = mPooledItemList[count - 1];
                    mPooledItemList.RemoveAt(count - 1);
                    tItem.SetVisible(true);
                }
            }
            tItem.ItemId = mCurItemIdCount;
            return tItem;

        }

        public void DestroyAllItem()
        {
            ClearTmpRecycledItem();
            int count = mPooledItemList.Count;
            for (int i = 0; i < count; ++i)
            {
                mPooledItemList[i].QueueFree();
            }
            mPooledItemList.Clear();
        }
        public LoopGridViewItem CreateItem()
        {
            LoopGridViewItem go;
            if (mPrefabObj != null)
            {
                go = mPrefabObj.Instantiate<LoopGridViewItem>();
                mItemParent.AddChild(go);
            }
            else
            {
                go = mChildObj.Duplicate() as LoopGridViewItem;
                mItemParent.AddChild(go);
            }
            go.SetVisible(true);
            go.SetScale(Vector2.One);
            go.SetRotation(0);
            go.SetPosition(Vector2.One);
            go.ItemPrefabName = mPrefabName;
            return go;
        }
        void RecycleItemReal(LoopGridViewItem item)
        {
            item.SetVisible(false);
            mPooledItemList.Add(item);
        }
        public void RecycleItem(LoopGridViewItem item)
        {
            item.PrevItem = null;
            item.NextItem = null;
            mTmpPooledItemList.Add(item);
        }
        public void ClearTmpRecycledItem()
        {
            int count = mTmpPooledItemList.Count;
            if (count == 0)
            {
                return;
            }
            for (int i = 0; i < count; ++i)
            {
                RecycleItemReal(mTmpPooledItemList[i]);
            }
            mTmpPooledItemList.Clear();
        }
    }
}
