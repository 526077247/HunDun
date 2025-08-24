using System;
using System.Collections.Generic;
using Godot;


namespace SuperScrollView
{
    public class ItemPool
    {
        PackedScene mPrefabObj;
        Control mChildObj;
        string mPrefabName;
        int mInitCreateCount = 1;
        float mPadding = 0;
        float mStartPosOffset = 0;
        List<LoopListViewItem2> mTmpPooledItemList = new List<LoopListViewItem2>();
        List<LoopListViewItem2> mPooledItemList = new List<LoopListViewItem2>();
        static int mCurItemIdCount = 0;
        Control mItemParent = null;

        public void Init(PackedScene prefabObj, float padding, float startPosOffset, int createCount, Control parent)
        {
            mPrefabObj = prefabObj;
            mPrefabName = mPrefabObj.GetName();
            mInitCreateCount = createCount;
            mPadding = padding;
            mStartPosOffset = startPosOffset;
            mItemParent = parent;
            for (int i = 0; i < mInitCreateCount; ++i)
            {
                LoopListViewItem2 tViewItem = CreateItem();
                RecycleItemReal(tViewItem);
            }
        }
        
        public void Init(Control childObj, float padding, float startPosOffset, int createCount, Control parent)
        {
            mChildObj = childObj;
            mPrefabName = mChildObj.GetName();
            mInitCreateCount = createCount;
            mPadding = padding;
            mStartPosOffset = startPosOffset;
            mItemParent = parent;
            childObj.SetVisible(false);
            for (int i = 0; i < mInitCreateCount; ++i)
            {
                LoopListViewItem2 tViewItem = CreateItem();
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
        public LoopListViewItem2 GetItem(int? index)
        {
            mCurItemIdCount++;
            LoopListViewItem2 tItem = null;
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
            tItem.Padding = mPadding;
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
        public LoopListViewItem2 CreateItem()
        {
            LoopListViewItem2 go;
            if (mPrefabObj != null)
            {
                go = mPrefabObj.Instantiate<LoopListViewItem2>();
                mItemParent.AddChild(go);
            }
            else
            {
                go = mChildObj.Duplicate() as LoopListViewItem2;
                mItemParent.AddChild(go);
            }
           
            go.SetVisible(true);
            go.SetVisible(true);
            go.SetScale(Vector2.One);
            go.SetRotation(0);
            go.SetPosition(Vector2.One);
            go.Name = mPrefabName;
            go.ItemPrefabName = mPrefabName;
            go.StartPosOffset = mStartPosOffset;
            return go;
        }
        void RecycleItemReal(LoopListViewItem2 item)
        {
            item.SetVisible(false);
            mPooledItemList.Add(item);
        }
        public void RecycleItem(LoopListViewItem2 item)
        {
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
