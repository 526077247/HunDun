using System;
using System.Collections.Generic;
using Godot;
namespace SuperScrollView
{
    
    public class ItemPrefabConfData
    {
        public PackedScene mItemPrefab = null;
        public Control mItemChild = null;
        public float mPadding = 0;
        public int mInitCreateCount = 0;
        public float mStartPosOffset = 0;
    }


    public class LoopListViewInitParam
    {
        // all the default values
        public float mDistanceForRecycle0 = 300; //mDistanceForRecycle0 should be larger than mDistanceForNew0
        public float mDistanceForNew0 = 200;
        public float mDistanceForRecycle1 = 300;//mDistanceForRecycle1 should be larger than mDistanceForNew1
        public float mDistanceForNew1 = 200;
        public float mItemDefaultWithPaddingSize = 20;//item's default size (with padding)
        
        public static LoopListViewInitParam CopyDefaultInitParam()
        {
            return new LoopListViewInitParam();
        }
    }


    public partial class LoopListView2 : ScrollContainer
    {
        
        Dictionary<string, ItemPool> mItemPoolDict = new Dictionary<string, ItemPool>();
        List<ItemPool> mItemPoolList = new List<ItemPool>();

        List<ItemPrefabConfData> mItemPrefabDataList = new List<ItemPrefabConfData>();


        private ListItemArrangeType mArrangeType = ListItemArrangeType.TopToBottom;
        public ListItemArrangeType ArrangeType { get { return mArrangeType; } set { mArrangeType = value; } }

        List<LoopListViewItem2> mItemList = new List<LoopListViewItem2>();
        Control mContainerTrans;

        float mItemDefaultWithPaddingSize = 20;
        int mItemTotalCount = 0;
        bool mIsVertList = false;
        System.Func<LoopListView2, int, LoopListViewItem2> mOnGetItemByIndex;
        Vector2[] mItemWorldCorners = new Vector2[4];
        Vector2[] mViewPortRectLocalCorners = new Vector2[4];
        int mCurReadyMinItemIndex = 0;
        int mCurReadyMaxItemIndex = 0;
        bool mNeedCheckNextMinItem = true;
        bool mNeedCheckNextMaxItem = true;
        ItemPosMgr mItemPosMgr = null;
        float mDistanceForRecycle0 = 300;
        float mDistanceForNew0 = 200;
        float mDistanceForRecycle1 = 300;
        float mDistanceForNew1 = 200;

        // PointerEventData mPointerEventData = null;
        // public System.Action<PointerEventData> mOnBeginDragAction = null;
        // public System.Action<PointerEventData> mOnDragingAction = null;
        // public System.Action<PointerEventData> mOnEndDragAction = null;
        int mLastItemIndex = 0;
        float mLastItemPadding = 0;
        
     
        
        bool mListViewInited = false;
        int mListUpdateCheckFrameCount = 0;

        public List<ItemPrefabConfData> ItemPrefabDataList
        {
            get
            {
                return mItemPrefabDataList;
            }
        }

        public List<LoopListViewItem2> ItemList
        {
            get
            {
                return mItemList;
            }
        }

        public bool IsVertList
        {
            get
            {
                return mIsVertList;
            }
        }
        public int ItemTotalCount
        {
            get
            {
                return mItemTotalCount;
            }
        }

        public Control ContainerTrans
        {
            get
            {
                return mContainerTrans;
            }
        }
        
        public bool IsListViewInited
        {
            get
            {
                return mListViewInited;
            }
        }
        
        public override void _Ready()
        {
            base._Ready();
            if (HasMeta("Items"))
            {
                var items = GetMeta("Items").AsGodotArray();
                for (int i = 0; i < items.Count; i++)
                {
                    var prefab = items[i].As<PackedScene>();
                    if (prefab != null)
                    {
                        mItemPrefabDataList.Add(new ItemPrefabConfData(){ mItemPrefab = prefab});
                    }
                    else
                    {
                        var path = items[i].As<NodePath>();
                        if (!string.IsNullOrEmpty(path))
                        {
                            var child = GetNode<Control>(path);
                            if (child != null)
                            {
                                mItemPrefabDataList.Add(new ItemPrefabConfData(){ mItemChild = child});
                            }
                            else
                            {
                                GD.PushError(path +" not Control");
                            }
                        }
                    }
                }
            }
            else
            {
                GD.PushError("Items not found");
            }

            if (HasMeta("ArrangeType"))
            {
                ArrangeType = (ListItemArrangeType)GetMeta("ArrangeType").AsInt32();
            }
             
        }

        
        public ItemPrefabConfData GetItemPrefabConfData(string prefabName)
        {
            foreach (ItemPrefabConfData data in mItemPrefabDataList)
            {
                if (data.mItemPrefab == null || data.mItemChild == null)
                {
                    GD.PushError("A item prefab is null ");
                    continue;
                }
                if (data.mItemPrefab != null && prefabName == data.mItemPrefab.GetName())
                {
                    return data;
                }
                if (data.mItemChild != null && prefabName == data.mItemChild.GetName())
                {
                    return data;
                }
            }
            return null;
        }

        public void SetDistanceForRecycle(float mDistanceForRecycle0, float mDistanceForRecycle1)
        {
            this.mDistanceForRecycle0 = mDistanceForRecycle0;
            this.mDistanceForRecycle1 = mDistanceForRecycle1;
        }

        public void SetDistanceForNew(float mDistanceForNew0, float mDistanceForNew1)
        {
            this.mDistanceForNew0 = mDistanceForNew0;
            this.mDistanceForNew1 = mDistanceForNew1;
        }

        public void OnItemPrefabChanged(string prefabName)
        {
            ItemPrefabConfData data = GetItemPrefabConfData(prefabName);
            if(data == null)
            {
                return;
            }
            ItemPool pool = null;
            if (mItemPoolDict.TryGetValue(prefabName, out pool) == false)
            {
                return;
            }
            int firstItemIndex = -1;
            Vector2 pos = Vector2.Zero;
            if(mItemList.Count > 0)
            {
                firstItemIndex = mItemList[0].ItemIndex;
                pos = mItemList[0].Position;
            }
            RecycleAllItem();
            ClearAllTmpRecycledItem();
            pool.DestroyAllItem();
            pool.Init(data.mItemPrefab, data.mPadding, data.mStartPosOffset,data.mInitCreateCount, mContainerTrans);
            if(firstItemIndex >= 0)
            {
                RefreshAllShownItemWithFirstIndexAndPos(firstItemIndex, pos);
            }
        }
        /*主要是做一些清理工作，清理一些回调或者缓存池*/
        public void ClearListView()
        {
            //回收所有的item
            SetListItemCount(0, true);
            int count = mItemPoolList.Count;
            for (int i = 0; i < count; ++i)
            {
                mItemPoolList[i].ClearPool();
            }
            mItemPoolList.Clear();
            mItemPoolDict.Clear();
            mOnGetItemByIndex = null;
            mListViewInited = false;
        }
        public void CleanUp(string name = null,Action<Control> beforeDestroy = null)
        {
            if (name == null)
            {
                int count = mItemPoolList.Count;
                for (int i = 0; i < count; ++i)
                {
                    mItemPoolList[i].CleanUp(beforeDestroy);
                }
            }
            else if(mItemPoolDict.TryGetValue(name ,out var pool))
            {
                pool.CleanUp(beforeDestroy);
            }
        }
        /*
        InitListView method is to initiate the LoopListView2 component. There are 3 parameters:
        itemTotalCount: the total item count in the listview. If this parameter is set -1, then means there are infinite items, and scrollbar would not be supported, and the ItemIndex can be from –MaxInt to +MaxInt. If this parameter is set a value >=0 , then the ItemIndex can only be from 0 to itemTotalCount -1.
        onGetItemByIndex: when a item is getting in the scrollrect viewport, and this Action will be called with the item’ index as a parameter, to let you create the item and update its content.
        */
        public void InitListView(int itemTotalCount,
            System.Func<LoopListView2, int, LoopListViewItem2> onGetItemByIndex,
            LoopListViewInitParam initParam = null)
        {
            if(initParam != null)
            {
                mDistanceForRecycle0 = initParam.mDistanceForRecycle0;
                mDistanceForNew0 = initParam.mDistanceForNew0;
                mDistanceForRecycle1 = initParam.mDistanceForRecycle1;
                mDistanceForNew1 = initParam.mDistanceForNew1;
                mItemDefaultWithPaddingSize = initParam.mItemDefaultWithPaddingSize;
            }
            
            if(mDistanceForRecycle0 <= mDistanceForNew0)
            {
                GD.PushError("mDistanceForRecycle0 should be bigger than mDistanceForNew0");
            }
            if (mDistanceForRecycle1 <= mDistanceForNew1)
            {
                GD.PushError("mDistanceForRecycle1 should be bigger than mDistanceForNew1");
            }
     
            mItemPosMgr = new ItemPosMgr(mItemDefaultWithPaddingSize);

            mContainerTrans = GetChild(0) as Control;
            
            mIsVertList = (mArrangeType == ListItemArrangeType.TopToBottom || mArrangeType == ListItemArrangeType.BottomToTop);
            VerticalScrollMode = mIsVertList?ScrollMode.ShowNever:ScrollMode.Disabled;
            HorizontalScrollMode = !mIsVertList?ScrollMode.ShowNever:ScrollMode.Disabled;
            
            AdjustAnchor(mContainerTrans);
            // AdjustContainerPivot(mContainerTrans);
            ClearListView();
            InitItemPool();
            mOnGetItemByIndex = onGetItemByIndex;
            if(mListViewInited == true)
            {
                GD.PushError("LoopListView2.InitListView method can be called only once.");
            }
            mListViewInited = true;
            ResetListView();
            // SetListItemCount(itemTotalCount, true);

            mItemTotalCount = itemTotalCount;
            
            mItemPosMgr.SetItemMaxCount(mItemTotalCount);
            mCurReadyMaxItemIndex = 0;
            mCurReadyMinItemIndex = 0;

            mNeedCheckNextMaxItem = true;
            mNeedCheckNextMinItem = true;
            UpdateContentSize();
        }
        
        
        public void ResetListView(bool resetPos = true)
        {
            // 左下角
            mViewPortRectLocalCorners[0] = new Vector2(0, Size.Y);
            // 左上角
            mViewPortRectLocalCorners[1] = Vector2.Zero;
            // 右上角
            mViewPortRectLocalCorners[2] = new Vector2(Size.X, 0);
            // 右下角
            mViewPortRectLocalCorners[3] = new Vector2(Size.X, Size.Y);
            if(resetPos)
            {
                mContainerTrans.Position = Vector2.Zero;
            }
        }


        /* 
        This method may use to set the item total count of the scrollview at runtime. 
        If this parameter is set a value >=0 , then the ItemIndex can only be from 0 to itemTotalCount -1.  
        If resetPos is set false, then the scrollrect’s content position will not changed after this method finished.
        */
        public void SetListItemCount(int itemCount, bool resetPos = true)
        {
            if(itemCount == mItemTotalCount)
            {
                return;
            }
          
            mItemTotalCount = itemCount;
            if (mItemTotalCount < 0)
            {
                GD.PushError("不支持设置itemCount<0");
                return;
            }
            
            mItemPosMgr.SetItemMaxCount(mItemTotalCount);
            
            if (mItemTotalCount == 0)
            {
                mCurReadyMaxItemIndex = 0;
                mCurReadyMinItemIndex = 0;
                mNeedCheckNextMaxItem = false;
                mNeedCheckNextMinItem = false;
                RecycleAllItem();
                ClearAllTmpRecycledItem();
                UpdateContentSize();
                return;
            }
            if(mCurReadyMaxItemIndex >= mItemTotalCount)
            {
                mCurReadyMaxItemIndex = mItemTotalCount - 1;
            }
           
            mNeedCheckNextMaxItem = true;
            mNeedCheckNextMinItem = true;
            if (resetPos)
            {
                MovePanelToItemIndex(0, 0);
                return;
            }
            if (mItemList.Count == 0)
            {
                MovePanelToItemIndex(0, 0);
                return;
            }
            int maxItemIndex = mItemTotalCount - 1;
            int lastItemIndex = mItemList[mItemList.Count - 1].ItemIndex;
            if (lastItemIndex <= maxItemIndex)
            {
                UpdateContentSize();
                UpdateAllShownItemsPos();
                return;
            }
            MovePanelToItemIndex(maxItemIndex, 0);

        }

        //To get the visible item by itemIndex. If the item is not visible, then this method return null.
        public LoopListViewItem2 GetShownItemByItemIndex(int itemIndex)
        {
            int count = mItemList.Count;
            if (count == 0)
            {
                return null;
            }
            if (itemIndex < mItemList[0].ItemIndex || itemIndex > mItemList[count - 1].ItemIndex)
            {
                return null;
            }
            int i = itemIndex - mItemList[0].ItemIndex;
            return mItemList[i];
        }


        public LoopListViewItem2 GetShownItemNearestItemIndex(int itemIndex)
        {
            int count = mItemList.Count;
            if (count == 0)
            {
                return null;
            }
            if (itemIndex < mItemList[0].ItemIndex )
            {
                return mItemList[0];
            }
            if (itemIndex > mItemList[count - 1].ItemIndex)
            {
                return mItemList[count - 1];
            }
            int i = itemIndex - mItemList[0].ItemIndex;
            return mItemList[i];
        }

        public int ShownItemCount
        {
            get
            {
                return mItemList.Count;
            }
        }

        public float ViewPortSize
        {
            get
            {
                if (mIsVertList)
                {
                    return GetSize().Y;
                }
                else
                {
                    return GetSize().X;
                }
            }
        }

        public float ViewPortWidth
        {
            get { return GetSize().X; }
        }
        public float ViewPortHeight
        {
            get { return GetSize().Y; }
        }


        /*
         All visible items is stored in a List<LoopListViewItem2> , which is named mItemList;
         this method is to get the visible item by the index in visible items list. The parameter index is from 0 to mItemList.Count.
        */
        public LoopListViewItem2 GetShownItemByIndex(int index)
        {
            int count = mItemList.Count;
            if(index < 0 || index >= count)
            {
                return null;
            }
            return mItemList[index];
        }

        public LoopListViewItem2 GetShownItemByIndexWithoutCheck(int index)
        {
            return mItemList[index];
        }

        public int GetIndexInShownItemList(LoopListViewItem2 item)
        {
            if(item == null)
            {
                return -1;
            }
            int count = mItemList.Count;
            if (count == 0)
            {
                return -1;
            }
            for (int i = 0; i < count; ++i)
            {
                if (mItemList[i] == item)
                {
                    return i;
                }
            }
            return -1;
        }


        public LoopListViewItem2 NewListViewItem(string itemPrefabName, int? index = null)
        {
            ItemPool pool = null;
            if (mItemPoolDict.TryGetValue(itemPrefabName, out pool) == false)
            {
                return null;
            }
            LoopListViewItem2 item = pool.GetItem(index);
            Control rf = item;
            rf.Reparent(mContainerTrans);
            rf.Scale = Vector2.One;
            rf.Position = Vector2.One;
            rf.Rotation = 0;
            item.ParentListView = this;
            return item;
        }

        /*
        For a vertical scrollrect, when a visible item’s height changed at runtime, then this method should be called to let the LoopListView2 component reposition all visible items’ position.
        For a horizontal scrollrect, when a visible item’s width changed at runtime, then this method should be called to let the LoopListView2 component reposition all visible items’ position.
        */
        public void OnItemSizeChanged(int itemIndex)
        {
            LoopListViewItem2 item = GetShownItemByItemIndex(itemIndex);
            if (item == null)
            {
                return;
            }
            if (mIsVertList)
            {
                SetItemSize(itemIndex, item.GetSize().Y, item.Padding);
            }
            else
            {
                SetItemSize(itemIndex, item.GetSize().X, item.Padding);
            }
            UpdateContentSize();
            UpdateAllShownItemsPos();
        }


        /*
        To update a item by itemIndex.if the itemIndex-th item is not visible, then this method will do nothing.
        Otherwise this method will first call onGetItemByIndex(itemIndex) to get a updated item and then reposition all visible items'position. 
        */
        public void RefreshItemByItemIndex(int itemIndex)
        {
            int count = mItemList.Count;
            if (count == 0)
            {
                return;
            }
            if (itemIndex < mItemList[0].ItemIndex || itemIndex > mItemList[count - 1].ItemIndex)
            {
                return;
            }
            int firstItemIndex = mItemList[0].ItemIndex;
            int i = itemIndex - firstItemIndex;
            LoopListViewItem2 curItem = mItemList[i];
            Vector2 pos = curItem.Position;
            RecycleItemTmp(curItem);
            LoopListViewItem2 newItem = GetNewItemByIndex(itemIndex);
            if (newItem == null)
            {
                RefreshAllShownItemWithFirstIndex(firstItemIndex);
                return;
            }
            mItemList[i] = newItem;
            if(mIsVertList)
            {
                pos.X = newItem.StartPosOffset;
            }
            else
            {
                pos.Y = newItem.StartPosOffset;
            }
            newItem.Position = pos;
            OnItemSizeChanged(itemIndex);
            ClearAllTmpRecycledItem();
        }
        

        /*
        This method will move the scrollrect content’s position to ( the positon of itemIndex-th item + offset ),
        and offset is from 0 to scrollrect viewport size. 
        */
        public void MovePanelToItemIndex(int itemIndex, float offset)
        {
            
            // mScrollRect.StopMovement();
           
            if (mItemTotalCount == 0)
            {
                return;
            }
            if(itemIndex < 0 && mItemTotalCount > 0)
            {
                return;
            }
            if (mItemTotalCount > 0 && itemIndex >= mItemTotalCount)
            {
                itemIndex = mItemTotalCount - 1;
            }
            if (offset < 0)
            {
                offset = 0;
            }
            Vector2 pos = Vector2.Zero;
            float viewPortSize = ViewPortSize;
            if (offset > viewPortSize)
            {
                offset = viewPortSize;
            }
            if (mArrangeType == ListItemArrangeType.TopToBottom)
            {
                float containerPos = mContainerTrans.Position.Y;
                if (containerPos > 0)
                {
                    containerPos = 0;
                }
                pos.Y = -containerPos - offset;
            }
            else if (mArrangeType == ListItemArrangeType.BottomToTop)
            {
                float containerPos = mContainerTrans.Position.Y;
                if (containerPos < 0)
                {
                    containerPos = 0;
                }
                pos.Y = -containerPos + offset;
            }
            else if (mArrangeType == ListItemArrangeType.LeftToRight)
            {
                float containerPos = mContainerTrans.Position.X;
                if (containerPos > 0)
                {
                    containerPos = 0;
                }
                pos.X = -containerPos + offset;
            }
            else if (mArrangeType == ListItemArrangeType.RightToLeft)
            {
                float containerPos = mContainerTrans.Position.X;
                if (containerPos < 0)
                {
                    containerPos = 0;
                }
                pos.X = -containerPos - offset;
            }

            RecycleAllItem();
            LoopListViewItem2 newItem = GetNewItemByIndex(itemIndex);
            if (newItem == null)
            {
                ClearAllTmpRecycledItem();
                return;
            }
            if (mIsVertList)
            {
                pos.X = newItem.StartPosOffset;
            }
            else
            {
                pos.Y = newItem.StartPosOffset;
            }
            newItem.Position = pos;
            if (mIsVertList)
            {
                SetItemSize(itemIndex, newItem.GetSize().Y, newItem.Padding);
            }
            else
            {
                SetItemSize(itemIndex, newItem.GetSize().X, newItem.Padding);
            }
            mItemList.Add(newItem);
            UpdateContentSize();
            UpdateListView(viewPortSize + 100, viewPortSize + 100, viewPortSize, viewPortSize);
            AdjustPanelPos();
            ClearAllTmpRecycledItem();
        }

        //update all visible items.
        public void RefreshAllShownItem()
        {
            int count = mItemList.Count;
            if (count == 0)
            {
                return;
            }
            RefreshAllShownItemWithFirstIndex(mItemList[0].ItemIndex);
        }


        public void RefreshAllShownItemWithFirstIndex(int firstItemIndex)
        {
            int count = mItemList.Count;
            if (count == 0)
            {
                return;
            }
            LoopListViewItem2 firstItem = mItemList[0];
            Vector2 pos = firstItem.Position;
            RecycleAllItem();
            for (int i = 0; i < count; ++i)
            {
                int curIndex = firstItemIndex + i;
                LoopListViewItem2 newItem = GetNewItemByIndex(curIndex);
                if (newItem == null)
                {
                    break;
                }
                if (mIsVertList)
                {
                    pos.X = newItem.StartPosOffset;
                }
                else
                {
                    pos.Y = newItem.StartPosOffset;
                }
                newItem.Position = pos;
                
                if (mIsVertList)
                {
                    SetItemSize(curIndex, newItem.GetSize().Y, newItem.Padding);
                }
                else
                {
                    SetItemSize(curIndex, newItem.GetSize().X, newItem.Padding);
                }
                
                mItemList.Add(newItem);
            }
            UpdateContentSize();
            UpdateAllShownItemsPos();
            ClearAllTmpRecycledItem();
        }


        public void RefreshAllShownItemWithFirstIndexAndPos(int firstItemIndex, Vector2 pos)
        {
            RecycleAllItem();
            LoopListViewItem2 newItem = GetNewItemByIndex(firstItemIndex);
            if (newItem == null)
            {
                return;
            }

            if (mIsVertList)
            {
                pos.X = newItem.StartPosOffset;
            }
            else
            {
                pos.Y = newItem.StartPosOffset;
            }

            newItem.Position = pos;

            if (mIsVertList)
            {
                SetItemSize(firstItemIndex, newItem.GetSize().Y, newItem.Padding);
            }
            else
            {
                SetItemSize(firstItemIndex, newItem.GetSize().X, newItem.Padding);
            }

            mItemList.Add(newItem);
            UpdateContentSize();
            UpdateAllShownItemsPos();
            UpdateListView(mDistanceForRecycle0, mDistanceForRecycle1, mDistanceForNew0, mDistanceForNew1);
            ClearAllTmpRecycledItem();
        }


        void RecycleItemTmp(LoopListViewItem2 item)
        {
            if (item == null)
            {
                return;
            }
            if (string.IsNullOrEmpty(item.ItemPrefabName))
            {
                return;
            }
            ItemPool pool = null;
            if (mItemPoolDict.TryGetValue(item.ItemPrefabName, out pool) == false)
            {
                return;
            }
            pool.RecycleItem(item);

        }


        void ClearAllTmpRecycledItem()
        {
            int count = mItemPoolList.Count;
            for(int i = 0;i<count;++i)
            {
                mItemPoolList[i].ClearTmpRecycledItem();
            }
        }


        void RecycleAllItem()
        {
            foreach (LoopListViewItem2 item in mItemList)
            {
                RecycleItemTmp(item);
            }
            mItemList.Clear();
        }
        
        void AdjustAnchor(Control rtf)
        {
            if (mArrangeType == ListItemArrangeType.BottomToTop)
            {
                rtf.AnchorBottom = 1;
                rtf.AnchorTop = 1;
            }
            else if (mArrangeType == ListItemArrangeType.TopToBottom)
            {
                rtf.AnchorBottom = 0;
                rtf.AnchorTop = 0;
            }
            else if (mArrangeType == ListItemArrangeType.LeftToRight)
            {
                rtf.AnchorLeft = 1;
                rtf.AnchorRight = 1;
            }
            else if (mArrangeType == ListItemArrangeType.RightToLeft)
            {
                rtf.AnchorLeft = 0;
                rtf.AnchorRight = 0;
            }
        }

        void InitItemPool()
        {
            foreach (ItemPrefabConfData data in mItemPrefabDataList)
            {
                if (data.mItemPrefab == null && data.mItemChild == null)
                {
                    GD.PushError("A item prefab is null ");
                    continue;
                }
                string prefabName;
                if(data.mItemPrefab != null)
                    prefabName= data.mItemPrefab.GetName();
                else
                    prefabName= data.mItemChild.GetName();
                if (mItemPoolDict.ContainsKey(prefabName))
                {
                    GD.PushError("A item prefab with name " + prefabName + " has existed!");
                    continue;
                }

                ItemPool pool;
                if (data.mItemChild != null)
                {
                    AdjustAnchor(data.mItemChild);
                    LoopListViewItem2 tItem = data.mItemChild as LoopListViewItem2;
                    if (tItem == null)
                    {
                        GD.PushError("A item prefab with name " + prefabName + " don't has LoopListViewItem2 script!");
                        continue;
                    }
                    pool = new ItemPool();
                    pool.Init(data.mItemChild, data.mPadding,data.mStartPosOffset, data.mInitCreateCount, mContainerTrans);
                }
                else
                {
                    CSharpScript script = data.mItemPrefab.GetScript().As<CSharpScript>();
                    if (script == null || !script.GetName().Contains("LoopListViewItem2"))
                    {
                        GD.PushError("A item prefab with name " + prefabName + " don't has LoopListViewItem2 script!");
                        continue;
                    }
                    pool = new ItemPool();
                    pool.Init(data.mItemPrefab, data.mPadding,data.mStartPosOffset, data.mInitCreateCount, mContainerTrans);
                }
                
                mItemPoolDict.Add(prefabName, pool);
                mItemPoolList.Add(pool);
            }
        }
        

        LoopListViewItem2 GetNewItemByIndex(int index)
        {
            if(index < 0)
            {
                return null;
            }
            if(mItemTotalCount > 0 && index >= mItemTotalCount)
            {
                return null;
            }
            var newItem = mOnGetItemByIndex(this, index);
            if (newItem == null)
            {
                return null;
            }
            newItem.ItemIndex = index;
            newItem.ItemCreatedCheckFrameCount = mListUpdateCheckFrameCount;
            return newItem;
        }


        void SetItemSize(int itemIndex, float itemSize,float padding)
        {
            mItemPosMgr.SetItemSize(itemIndex, itemSize+padding);
            if(itemIndex >= mLastItemIndex)
            {
                mLastItemIndex = itemIndex;
                mLastItemPadding = padding;
            }
        }

        bool GetPlusItemIndexAndPosAtGivenPos(float pos, ref int index, ref float itemPos)
        {
            return mItemPosMgr.GetItemIndexAndPosAtGivenPos(pos, ref index, ref itemPos);
        }


        float GetItemPos(int itemIndex)
        {
            return mItemPosMgr.GetItemPos(itemIndex);
        }

        void AdjustPanelPos()
        {
            int count = mItemList.Count;
            if (count == 0)
            {
                return;
            }
            UpdateAllShownItemsPos();
            float viewPortSize = ViewPortSize;
            float contentSize = GetContentPanelSize();
            if (mArrangeType == ListItemArrangeType.TopToBottom)
            {
                if (contentSize <= viewPortSize)
                {
                    Vector2 pos = mContainerTrans.Position;
                    pos.Y = 0;
                    mContainerTrans.Position = pos;
                    mItemList[0].Position = new Vector2(mItemList[0].StartPosOffset,0);
                    UpdateAllShownItemsPos();
                    return;
                }
                LoopListViewItem2 tViewItem0 = mItemList[0];
                tViewItem0.GetViewCorners(mItemWorldCorners);
                Vector2 topPos0 = mItemWorldCorners[1];
                if (topPos0.Y > mViewPortRectLocalCorners[1].Y)
                {
                    Vector2 pos = mContainerTrans.Position;
                    pos.Y = 0;
                    mContainerTrans.Position = pos;
                    mItemList[0].Position = new Vector2(mItemList[0].StartPosOffset, 0);
                    UpdateAllShownItemsPos();
                    return;
                }
                LoopListViewItem2 tViewItem1 = mItemList[mItemList.Count - 1];
                tViewItem1.GetViewCorners(mItemWorldCorners);
                Vector2 downPos1 = mItemWorldCorners[0];
                float d = downPos1.Y - mViewPortRectLocalCorners[0].Y;
                if (d < 0)
                {
                    Vector2 pos = mItemList[0].Position;
                    pos.Y = pos.Y - d;
                    mItemList[0].Position = pos;
                    UpdateAllShownItemsPos();
                    return;
                }
            }
            else if (mArrangeType == ListItemArrangeType.BottomToTop)
            {
                if (contentSize <= viewPortSize)
                {
                    Vector2 pos = mContainerTrans.Position;
                    pos.Y = 0;
                    mContainerTrans.Position = pos;
                    mItemList[0].Position = new Vector2(mItemList[0].StartPosOffset, 0);
                    UpdateAllShownItemsPos();
                    return;
                }
                LoopListViewItem2 tViewItem0 = mItemList[0];
                tViewItem0.GetViewCorners(mItemWorldCorners);
                Vector2 downPos0 = mItemWorldCorners[0];
                if (downPos0.Y < mViewPortRectLocalCorners[0].Y)
                {
                    Vector2 pos = mContainerTrans.Position;
                    pos.Y = 0;
                    mContainerTrans.Position = pos;
                    mItemList[0].Position = new Vector2(mItemList[0].StartPosOffset, 0);
                    UpdateAllShownItemsPos();
                    return;
                }
                LoopListViewItem2 tViewItem1 = mItemList[mItemList.Count - 1];
                tViewItem1.GetViewCorners(mItemWorldCorners);
                Vector2 topPos1 = mItemWorldCorners[1];
                float d = mViewPortRectLocalCorners[1].Y - topPos1.Y;
                if (d < 0)
                {
                    Vector2 pos = mItemList[0].Position;
                    pos.Y = pos.Y + d;
                    mItemList[0].Position = pos;
                    UpdateAllShownItemsPos();
                    return;
                }
            }
            else if (mArrangeType == ListItemArrangeType.LeftToRight)
            {
                if (contentSize <= viewPortSize)
                {
                    Vector2 pos = mContainerTrans.Position;
                    pos.X = 0;
                    mContainerTrans.Position = pos;
                    mItemList[0].Position = new Vector2(0,mItemList[0].StartPosOffset);
                    UpdateAllShownItemsPos();
                    return;
                }
                LoopListViewItem2 tViewItem0 = mItemList[0];
                tViewItem0.GetViewCorners(mItemWorldCorners);
                Vector2 leftPos0 = mItemWorldCorners[1];
                if (leftPos0.X > mViewPortRectLocalCorners[1].X)
                {
                    Vector2 pos = mContainerTrans.Position;
                    pos.X = 0;
                    mContainerTrans.Position = pos;
                    mItemList[0].Position = new Vector2(0, mItemList[0].StartPosOffset);
                    UpdateAllShownItemsPos();
                    return;
                }
                LoopListViewItem2 tViewItem1 = mItemList[mItemList.Count - 1];
                tViewItem1.GetViewCorners(mItemWorldCorners);
                Vector2 rightPos1 = mItemWorldCorners[2];
                float d = mViewPortRectLocalCorners[2].X - rightPos1.X;
                if (d > 0)
                {
                    Vector2 pos = mItemList[0].Position;
                    pos.X = pos.X + d;
                    mItemList[0].Position = pos;
                    UpdateAllShownItemsPos();
                    return;
                }
            }
            else if (mArrangeType == ListItemArrangeType.RightToLeft)
            {
                if (contentSize <= viewPortSize)
                {
                    Vector2 pos = mContainerTrans.Position;
                    pos.X = 0;
                    mContainerTrans.Position = pos;
                    mItemList[0].Position = new Vector2(0, mItemList[0].StartPosOffset);
                    UpdateAllShownItemsPos();
                    return;
                }
                LoopListViewItem2 tViewItem0 = mItemList[0];
                tViewItem0.GetViewCorners(mItemWorldCorners);
                Vector2 rightPos0 = mItemWorldCorners[2];
                if (rightPos0.X < mViewPortRectLocalCorners[2].X)
                {
                    Vector2 pos = mContainerTrans.Position;
                    pos.X = 0;
                    mContainerTrans.Position = pos;
                    mItemList[0].Position = new Vector2(0, mItemList[0].StartPosOffset);
                    UpdateAllShownItemsPos();
                    return;
                }
                LoopListViewItem2 tViewItem1 = mItemList[mItemList.Count - 1];
                tViewItem1.GetViewCorners(mItemWorldCorners);
                Vector2 leftPos1 = mItemWorldCorners[1];
                float d = leftPos1.X - mViewPortRectLocalCorners[1].X;
                if (d > 0)
                {
                    Vector2 pos = mItemList[0].Position;
                    pos.X = pos.X - d;
                    mItemList[0].Position = pos;
                    UpdateAllShownItemsPos();
                    return;
                }
            }



        }

        public override void _Process(double delta)
        {
            base._Process(delta);
            if(mListViewInited == false)
            {
                return;
            }
            
            mItemPosMgr.Update(false);
           
            UpdateListView(mDistanceForRecycle0, mDistanceForRecycle1, mDistanceForNew0, mDistanceForNew1);
            ClearAllTmpRecycledItem();
        }
        private bool islock = false;
        public void UpdateListView(float distanceForRecycle0, float distanceForRecycle1, float distanceForNew0, float distanceForNew1)
        {
            if(islock ) return;
            mListUpdateCheckFrameCount++;
            if (mIsVertList)
            {
                bool needContinueCheck = true;
                int checkCount = 0;
                int maxCount = 9999;
                while (needContinueCheck)
                {
                    checkCount++;
                    if(checkCount >= maxCount)
                    {
                        GD.PushError("UpdateListView Vertical while loop " + checkCount + " times! something is wrong!");
                        islock = true;
                        return;
                        break;
                    }
                    needContinueCheck = UpdateForVertList(distanceForRecycle0, distanceForRecycle1, distanceForNew0, distanceForNew1);
                }
            }
            else
            {
                bool needContinueCheck = true;
                int checkCount = 0;
                int maxCount = 9999;
                while (needContinueCheck)
                {
                    checkCount++;
                    if (checkCount >= maxCount)
                    {
                        GD.PushError("UpdateListView  Horizontal while loop " + checkCount + " times! something is wrong!");
                        break;
                    }
                    needContinueCheck = UpdateForHorizontalList(distanceForRecycle0, distanceForRecycle1, distanceForNew0, distanceForNew1);
                }
            }

        }
        
        bool UpdateForVertList(float distanceForRecycle0,float distanceForRecycle1,float distanceForNew0, float distanceForNew1)
        {
            if (mItemTotalCount == 0)
            {
                if(mItemList.Count > 0)
                {
                    RecycleAllItem();
                }
                return false;
            }
            if (mArrangeType == ListItemArrangeType.TopToBottom)
            {
                int itemListCount = mItemList.Count;
                if (itemListCount == 0)
                {
                    float curY = mContainerTrans.Position.Y;
                    if (curY > 0)
                    {
                        curY = 0;
                    }
                    int index = 0;
                    float pos = -curY;
                    
                    if(GetPlusItemIndexAndPosAtGivenPos(curY, ref index, ref pos) == false)
                    {
                        return false;
                    }
                    pos = -pos;
                    
                    LoopListViewItem2 newItem = GetNewItemByIndex(index);
                    if (newItem == null)
                    {
                        return false;
                    }
                    SetItemSize(index, newItem.GetSize().Y, newItem.Padding);
                    mItemList.Add(newItem);
                    newItem.Position = new Vector2(newItem.StartPosOffset, pos);
                    UpdateContentSize();
                    return true;
                }
                LoopListViewItem2 tViewItem0 = mItemList[0];
                tViewItem0.GetViewCorners(mItemWorldCorners);
                Vector2 topPos0 = mItemWorldCorners[1];
                Vector2 downPos0 = mItemWorldCorners[0];
                
                if (tViewItem0.ItemCreatedCheckFrameCount != mListUpdateCheckFrameCount
                    && mViewPortRectLocalCorners[1].Y - downPos0.Y > distanceForRecycle0)
                {
                    mItemList.RemoveAt(0);
                    RecycleItemTmp(tViewItem0);
                    return true;
                }

                LoopListViewItem2 tViewItem1 = mItemList[mItemList.Count - 1];
                tViewItem1.GetViewCorners(mItemWorldCorners);
                Vector2 topPos1 = mItemWorldCorners[1];
                Vector2 downPos1 = mItemWorldCorners[0];
                if (tViewItem1.ItemCreatedCheckFrameCount != mListUpdateCheckFrameCount
                    && topPos1.Y - mViewPortRectLocalCorners[0].Y > distanceForRecycle1)
                {
                    mItemList.RemoveAt(mItemList.Count - 1);
                    RecycleItemTmp(tViewItem1);
                    return true;
                }
                // 检查是否需要添加新的底部项
                if (downPos1.Y - mViewPortRectLocalCorners[0].Y  < distanceForNew1)
                {
                    if(tViewItem1.ItemIndex > mCurReadyMaxItemIndex)
                    {
                        mCurReadyMaxItemIndex = tViewItem1.ItemIndex;
                        mNeedCheckNextMaxItem = true;
                    }
                    int nIndex = tViewItem1.ItemIndex + 1;
                    
                    if (nIndex <= mCurReadyMaxItemIndex || mNeedCheckNextMaxItem)
                    {
                        LoopListViewItem2 newItem = GetNewItemByIndex(nIndex);
                        if (newItem == null)
                        {
                            mCurReadyMaxItemIndex = tViewItem1.ItemIndex;
                            mNeedCheckNextMaxItem = false;
                            CheckIfNeedUpdateItemPos();
                        }
                        else
                        {
                            SetItemSize(nIndex, newItem.GetSize().Y, newItem.Padding);
                            mItemList.Add(newItem);
                            float y = tViewItem1.Position.Y + tViewItem1.GetSize().Y + tViewItem1.Padding;
                            newItem.Position = new Vector2(newItem.StartPosOffset, y);
                            UpdateContentSize();
        
                            CheckIfNeedUpdateItemPos();

                            if (nIndex > mCurReadyMaxItemIndex)
                            {
                                mCurReadyMaxItemIndex = nIndex;
                            }
                            return true;
                        }
                    }
                }

                //检查是否需要添加新的顶部项
                if (mViewPortRectLocalCorners[1].Y - topPos0.Y< distanceForNew0)
                {
                    if(tViewItem0.ItemIndex < mCurReadyMinItemIndex)
                    {
                        mCurReadyMinItemIndex = tViewItem0.ItemIndex;
                        mNeedCheckNextMinItem = true;
                    }
                    int nIndex = tViewItem0.ItemIndex - 1;
                    if (nIndex >= mCurReadyMinItemIndex || mNeedCheckNextMinItem)
                    {
                        LoopListViewItem2 newItem = GetNewItemByIndex(nIndex);
                        if (newItem == null)
                        {
                            mCurReadyMinItemIndex = tViewItem0.ItemIndex;
                            mNeedCheckNextMinItem = false;
                        }
                        else
                        {
                            
                            SetItemSize(nIndex, newItem.GetSize().Y, newItem.Padding);
                            mItemList.Insert(0, newItem);
                            float y = tViewItem0.Position.Y - newItem.GetSize().Y - newItem.Padding;
                            newItem.Position = new Vector2(newItem.StartPosOffset, y);
                            // GD.Print("newItem.Position "+newItem.Position);
                            UpdateContentSize();
                            CheckIfNeedUpdateItemPos();
                            if (nIndex < mCurReadyMinItemIndex)
                            {
                                mCurReadyMinItemIndex = nIndex;
                            }
                            return true;
                        }
                        
                    }

                }

            }
            else
            {
                
                if (mItemList.Count == 0)
                {
                    float curY = mContainerTrans.Position.Y;
                    if (curY < 0)
                    {
                        curY = 0;
                    }
                    int index = 0;
                    float pos = -curY;
                    if(GetPlusItemIndexAndPosAtGivenPos(-curY, ref index, ref pos) == false)
                    {
                        return false;
                    }
                    LoopListViewItem2 newItem = GetNewItemByIndex(index);
                    if (newItem == null)
                    {
                        return false;
                    }
                    
                    SetItemSize(index, newItem.GetSize().Y, newItem.Padding);
                    
                    mItemList.Add(newItem);
                    newItem.Position = new Vector2(newItem.StartPosOffset, pos);
                    UpdateContentSize();
                    return true;
                }
                LoopListViewItem2 tViewItem0 = mItemList[0];
                tViewItem0.GetViewCorners(mItemWorldCorners);
                Vector2 topPos0 = mItemWorldCorners[1];
                Vector2 downPos0 = mItemWorldCorners[0];

                if (tViewItem0.ItemCreatedCheckFrameCount != mListUpdateCheckFrameCount
                    && mViewPortRectLocalCorners[0].Y - topPos0.Y > distanceForRecycle0)
                {
                    mItemList.RemoveAt(0);
                    RecycleItemTmp(tViewItem0);
                    return true;
                }

                LoopListViewItem2 tViewItem1 = mItemList[mItemList.Count - 1];
                tViewItem1.GetViewCorners(mItemWorldCorners);
                Vector2 topPos1 = mItemWorldCorners[1];
                Vector2 downPos1 = mItemWorldCorners[0];
                if (tViewItem1.ItemCreatedCheckFrameCount != mListUpdateCheckFrameCount
                     && mViewPortRectLocalCorners[1].Y - downPos1.Y> distanceForRecycle1)
                {
                    mItemList.RemoveAt(mItemList.Count - 1);
                    RecycleItemTmp(tViewItem1);
                    return true;
                }

                if (mViewPortRectLocalCorners[1].Y - topPos1.Y< distanceForNew1)
                {
                    if (tViewItem1.ItemIndex > mCurReadyMaxItemIndex)
                    {
                        mCurReadyMaxItemIndex = tViewItem1.ItemIndex;
                        mNeedCheckNextMaxItem = true;
                    }
                    int nIndex = tViewItem1.ItemIndex + 1;
                    if (nIndex <= mCurReadyMaxItemIndex || mNeedCheckNextMaxItem)
                    {
                        LoopListViewItem2 newItem = GetNewItemByIndex(nIndex);
                        if (newItem == null)
                        {
                            mNeedCheckNextMaxItem = false;
                            CheckIfNeedUpdateItemPos();
                        }
                        else
                        {
                            SetItemSize(nIndex, newItem.GetSize().Y, newItem.Padding);
                            mItemList.Add(newItem);
                            float y = tViewItem1.Position.Y - tViewItem1.GetSize().Y - tViewItem1.Padding;
                            newItem.Position = new Vector2(newItem.StartPosOffset, y);
                            UpdateContentSize();
                            CheckIfNeedUpdateItemPos();
                            if (nIndex > mCurReadyMaxItemIndex)
                            {
                                mCurReadyMaxItemIndex = nIndex;
                            }
                            return true;
                        }
                        
                    }

                }


                if (downPos0.Y - mViewPortRectLocalCorners[0].Y < distanceForNew0)
                {
                    if (tViewItem0.ItemIndex < mCurReadyMinItemIndex)
                    {
                        mCurReadyMinItemIndex = tViewItem0.ItemIndex;
                        mNeedCheckNextMinItem = true;
                    }
                    int nIndex = tViewItem0.ItemIndex - 1;
                    if (nIndex >= mCurReadyMinItemIndex || mNeedCheckNextMinItem)
                    {
                        LoopListViewItem2 newItem = GetNewItemByIndex(nIndex);
                        if (newItem == null)
                        {
                            mNeedCheckNextMinItem = false;
                            return false;
                        }
                        else
                        {
                            SetItemSize(nIndex, newItem.GetSize().Y, newItem.Padding);
                            mItemList.Insert(0, newItem);
                            float y = tViewItem0.Position.Y + newItem.GetSize().Y + newItem.Padding;
                            newItem.Position = new Vector2(newItem.StartPosOffset, y);
                            UpdateContentSize();
                            CheckIfNeedUpdateItemPos();
                            if (nIndex < mCurReadyMinItemIndex)
                            {
                                mCurReadyMinItemIndex = nIndex;
                            }
                            return true;
                        }
                        
                    }
                }


            }

            return false;

        }

        bool UpdateForHorizontalList(float distanceForRecycle0, float distanceForRecycle1, float distanceForNew0,
            float distanceForNew1)
        {
            if (mItemTotalCount == 0)
            {
                if (mItemList.Count > 0)
                {
                    RecycleAllItem();
                }

                return false;
            }

            if (mArrangeType == ListItemArrangeType.LeftToRight)
            {

                if (mItemList.Count == 0)
                {
                    float curX = mContainerTrans.Position.X;
                    if (curX > 0)
                    {
                        curX = 0;
                    }

                    int index = 0;
                    float pos = -curX;

                    if (GetPlusItemIndexAndPosAtGivenPos(-curX, ref index, ref pos) == false)
                    {
                        return false;
                    }

                    LoopListViewItem2 newItem = GetNewItemByIndex(index);
                    if (newItem == null)
                    {
                        return false;
                    }

                    SetItemSize(index, newItem.GetSize().X, newItem.Padding);

                    mItemList.Add(newItem);
                    newItem.Position = new Vector2(pos, newItem.StartPosOffset);
                    UpdateContentSize();
                    return true;
                }

                LoopListViewItem2 tViewItem0 = mItemList[0];
                tViewItem0.GetViewCorners(mItemWorldCorners);
                Vector2 leftPos0 = mItemWorldCorners[1];
                Vector2 rightPos0 = mItemWorldCorners[2];

                if (tViewItem0.ItemCreatedCheckFrameCount != mListUpdateCheckFrameCount
                    && mViewPortRectLocalCorners[1].X - rightPos0.X > distanceForRecycle0)
                {
                    mItemList.RemoveAt(0);
                    RecycleItemTmp(tViewItem0);

                    UpdateContentSize();
                    CheckIfNeedUpdateItemPos();

                    return true;
                }

                LoopListViewItem2 tViewItem1 = mItemList[mItemList.Count - 1];
                tViewItem1.GetViewCorners(mItemWorldCorners);
                Vector2 leftPos1 = mItemWorldCorners[1];
                Vector2 rightPos1 = mItemWorldCorners[2];
                if (tViewItem1.ItemCreatedCheckFrameCount != mListUpdateCheckFrameCount
                    && leftPos1.X - mViewPortRectLocalCorners[2].X > distanceForRecycle1)
                {
                    mItemList.RemoveAt(mItemList.Count - 1);
                    RecycleItemTmp(tViewItem1);

                    UpdateContentSize();
                    CheckIfNeedUpdateItemPos();

                    return true;
                }



                if (rightPos1.X - mViewPortRectLocalCorners[2].X < distanceForNew1)
                {
                    if (tViewItem1.ItemIndex > mCurReadyMaxItemIndex)
                    {
                        mCurReadyMaxItemIndex = tViewItem1.ItemIndex;
                        mNeedCheckNextMaxItem = true;
                    }

                    int nIndex = tViewItem1.ItemIndex + 1;
                    if (nIndex <= mCurReadyMaxItemIndex || mNeedCheckNextMaxItem)
                    {
                        LoopListViewItem2 newItem = GetNewItemByIndex(nIndex);
                        if (newItem == null)
                        {
                            mCurReadyMaxItemIndex = tViewItem1.ItemIndex;
                            mNeedCheckNextMaxItem = false;
                            CheckIfNeedUpdateItemPos();
                        }
                        else
                        {

                            SetItemSize(nIndex, newItem.GetSize().X, newItem.Padding);

                            mItemList.Add(newItem);
                            float x = tViewItem1.Position.X + tViewItem1.GetSize().X + tViewItem1.Padding;
                            newItem.Position = new Vector2(x, newItem.StartPosOffset);
                            UpdateContentSize();
                            CheckIfNeedUpdateItemPos();

                            if (nIndex > mCurReadyMaxItemIndex)
                            {
                                mCurReadyMaxItemIndex = nIndex;
                            }

                            return true;
                        }

                    }

                }

                if (mViewPortRectLocalCorners[1].X - leftPos0.X < distanceForNew0)
                {
                    if (tViewItem0.ItemIndex < mCurReadyMinItemIndex)
                    {
                        mCurReadyMinItemIndex = tViewItem0.ItemIndex;
                        mNeedCheckNextMinItem = true;
                    }

                    int nIndex = tViewItem0.ItemIndex - 1;
                    if (nIndex >= mCurReadyMinItemIndex || mNeedCheckNextMinItem)
                    {
                        LoopListViewItem2 newItem = GetNewItemByIndex(nIndex);
                        if (newItem == null)
                        {
                            mCurReadyMinItemIndex = tViewItem0.ItemIndex;
                            mNeedCheckNextMinItem = false;
                        }
                        else
                        {

                            SetItemSize(nIndex, newItem.GetSize().X, newItem.Padding);

                            mItemList.Insert(0, newItem);
                            float x = tViewItem0.Position.X - newItem.GetSize().X - newItem.Padding;
                            newItem.Position = new Vector2(x, newItem.StartPosOffset);
                            UpdateContentSize();
                            CheckIfNeedUpdateItemPos();
                            if (nIndex < mCurReadyMinItemIndex)
                            {
                                mCurReadyMinItemIndex = nIndex;
                            }

                            return true;
                        }

                    }

                }

            }
            else
            {

                if (mItemList.Count == 0)
                {
                    float curX = mContainerTrans.Position.X;
                    if (curX < 0)
                    {
                        curX = 0;
                    }

                    int index = 0;
                    float pos = -curX;

                    if (GetPlusItemIndexAndPosAtGivenPos(curX, ref index, ref pos) == false)
                    {
                        return false;
                    }

                    pos = -pos;

                    LoopListViewItem2 newItem = GetNewItemByIndex(index);
                    if (newItem == null)
                    {
                        return false;
                    }

                    SetItemSize(index, newItem.GetSize().X, newItem.Padding);

                    mItemList.Add(newItem);
                    newItem.Position = new Vector2(pos, newItem.StartPosOffset);
                    UpdateContentSize();
                    return true;
                }

                LoopListViewItem2 tViewItem0 = mItemList[0];
                tViewItem0.GetViewCorners(mItemWorldCorners);
                Vector2 leftPos0 = mItemWorldCorners[1];
                Vector2 rightPos0 = mItemWorldCorners[2];

                if (tViewItem0.ItemCreatedCheckFrameCount != mListUpdateCheckFrameCount
                    && leftPos0.X - mViewPortRectLocalCorners[2].X > distanceForRecycle0)
                {
                    mItemList.RemoveAt(0);
                    RecycleItemTmp(tViewItem0);

                    UpdateContentSize();
                    CheckIfNeedUpdateItemPos();

                    return true;
                }

                LoopListViewItem2 tViewItem1 = mItemList[mItemList.Count - 1];
                tViewItem1.GetViewCorners(mItemWorldCorners);
                Vector2 leftPos1 = mItemWorldCorners[1];
                Vector2 rightPos1 = mItemWorldCorners[2];
                if (tViewItem1.ItemCreatedCheckFrameCount != mListUpdateCheckFrameCount
                    && mViewPortRectLocalCorners[1].X - rightPos1.X > distanceForRecycle1)
                {
                    mItemList.RemoveAt(mItemList.Count - 1);
                    RecycleItemTmp(tViewItem1);

                    UpdateContentSize();
                    CheckIfNeedUpdateItemPos();

                    return true;
                }



                if (mViewPortRectLocalCorners[1].X - leftPos1.X < distanceForNew1)
                {
                    if (tViewItem1.ItemIndex > mCurReadyMaxItemIndex)
                    {
                        mCurReadyMaxItemIndex = tViewItem1.ItemIndex;
                        mNeedCheckNextMaxItem = true;
                    }

                    int nIndex = tViewItem1.ItemIndex + 1;
                    if (nIndex <= mCurReadyMaxItemIndex || mNeedCheckNextMaxItem)
                    {
                        LoopListViewItem2 newItem = GetNewItemByIndex(nIndex);
                        if (newItem == null)
                        {
                            mCurReadyMaxItemIndex = tViewItem1.ItemIndex;
                            mNeedCheckNextMaxItem = false;
                            CheckIfNeedUpdateItemPos();
                        }
                        else
                        {

                            SetItemSize(nIndex, newItem.GetSize().X, newItem.Padding);

                            mItemList.Add(newItem);
                            float x = tViewItem1.Position.X - tViewItem1.GetSize().X - tViewItem1.Padding;
                            newItem.Position = new Vector2(x, newItem.StartPosOffset);
                            UpdateContentSize();
                            CheckIfNeedUpdateItemPos();

                            if (nIndex > mCurReadyMaxItemIndex)
                            {
                                mCurReadyMaxItemIndex = nIndex;
                            }

                            return true;
                        }

                    }

                }

                if (rightPos0.X - mViewPortRectLocalCorners[2].X < distanceForNew0)
                {
                    if (tViewItem0.ItemIndex < mCurReadyMinItemIndex)
                    {
                        mCurReadyMinItemIndex = tViewItem0.ItemIndex;
                        mNeedCheckNextMinItem = true;
                    }

                    int nIndex = tViewItem0.ItemIndex - 1;
                    if (nIndex >= mCurReadyMinItemIndex || mNeedCheckNextMinItem)
                    {
                        LoopListViewItem2 newItem = GetNewItemByIndex(nIndex);
                        if (newItem == null)
                        {
                            mCurReadyMinItemIndex = tViewItem0.ItemIndex;
                            mNeedCheckNextMinItem = false;
                        }
                        else
                        {

                            SetItemSize(nIndex, newItem.GetSize().X, newItem.Padding);

                            mItemList.Insert(0, newItem);
                            float x = tViewItem0.Position.X + newItem.GetSize().X + newItem.Padding;
                            newItem.Position = new Vector2(x, newItem.StartPosOffset);
                            UpdateContentSize();
                            CheckIfNeedUpdateItemPos();
                            if (nIndex < mCurReadyMinItemIndex)
                            {
                                mCurReadyMinItemIndex = nIndex;
                            }

                            return true;
                        }

                    }

                }

            }

            return false;

        }

        float GetContentPanelSize()
        {
            float tTotalSize = mItemPosMgr.mTotalSize > 0 ? (mItemPosMgr.mTotalSize - mLastItemPadding) : 0;
            if(tTotalSize < 0)
            {
                tTotalSize = 0;
            }
            return tTotalSize;
        }


        void CheckIfNeedUpdateItemPos()
        {
            int count = mItemList.Count;
            if (count == 0)
            {
                return;
            }

            LoopListViewItem2 firstItem = mItemList[0];
            LoopListViewItem2 lastItem = mItemList[mItemList.Count - 1];
            float viewMaxSize = GetContentPanelSize();
            if (mArrangeType == ListItemArrangeType.TopToBottom)
            {
                if (firstItem.TopY < 0 || (firstItem.ItemIndex == mCurReadyMinItemIndex && firstItem.TopY != 0))
                {
                    UpdateAllShownItemsPos();
                    return;
                }

                if (lastItem.BottomY > viewMaxSize ||
                    (lastItem.ItemIndex == mCurReadyMaxItemIndex && lastItem.BottomY != viewMaxSize))
                {
                    UpdateAllShownItemsPos();
                    return;
                }

            }
            else if (mArrangeType == ListItemArrangeType.BottomToTop)
            {
                if (firstItem.BottomY > 0 || (firstItem.ItemIndex == mCurReadyMinItemIndex && firstItem.BottomY != 0))
                {
                    UpdateAllShownItemsPos();
                    return;
                }

                if ((-lastItem.TopY) > viewMaxSize ||
                    (lastItem.ItemIndex == mCurReadyMaxItemIndex && (-lastItem.TopY) != viewMaxSize))
                {
                    UpdateAllShownItemsPos();
                    return;
                }
            }
            else if (mArrangeType == ListItemArrangeType.LeftToRight)
            {
                if (firstItem.LeftX < 0 || (firstItem.ItemIndex == mCurReadyMinItemIndex && firstItem.LeftX != 0))
                {
                    UpdateAllShownItemsPos();
                    return;
                }

                if ((lastItem.RightX) > viewMaxSize ||
                    (lastItem.ItemIndex == mCurReadyMaxItemIndex && lastItem.RightX != viewMaxSize))
                {
                    UpdateAllShownItemsPos();
                    return;
                }

            }
            else if (mArrangeType == ListItemArrangeType.RightToLeft)
            {
                if (firstItem.RightX > 0 || (firstItem.ItemIndex == mCurReadyMinItemIndex && firstItem.RightX != 0))
                {
                    UpdateAllShownItemsPos();
                    return;
                }

                if ((-lastItem.LeftX) > viewMaxSize ||
                    (lastItem.ItemIndex == mCurReadyMaxItemIndex && (-lastItem.LeftX) != viewMaxSize))
                {
                    UpdateAllShownItemsPos();
                    return;
                }

            }

        }


        void UpdateAllShownItemsPos()
        {
            int count = mItemList.Count;
            if (count == 0)
            {
                return;
            }

            if (mArrangeType == ListItemArrangeType.TopToBottom)
            {
                float pos = GetItemPos(mItemList[0].ItemIndex);
                
                float pos1 = mItemList[0].Position.Y;
                float d = pos + pos1;
                float curY = pos;
                for (int i = 0; i < count; ++i)
                {
                    LoopListViewItem2 item = mItemList[i];
                    item.Position = new Vector2(item.StartPosOffset, curY);
                    curY = curY + item.GetSize().Y + item.Padding;
                }
                if(d != 0)
                {
                    Vector2 p = mContainerTrans.Position;
                    p.Y = p.Y - d;
                    mContainerTrans.Position = p;
                    GD.Print(mContainerTrans.Position+"  "+mContainerTrans.GetSize());
                }
                
            }
            else if(mArrangeType == ListItemArrangeType.BottomToTop)
            {
                float pos = -GetItemPos(mItemList[0].ItemIndex);
                float pos1 = mItemList[0].Position.Y;
                float d = pos - pos1;
                float curY = pos;
                for (int i = 0; i < count; ++i)
                {
                    LoopListViewItem2 item = mItemList[i];
                    item.Position = new Vector2(item.StartPosOffset, curY);
                    curY = curY - item.GetSize().Y - item.Padding;
                }
                if(d != 0)
                {
                    Vector2 p = mContainerTrans.Position;
                    p.Y = p.Y - d;
                    mContainerTrans.Position = p;
                }
            }
            else if (mArrangeType == ListItemArrangeType.LeftToRight)
            {
                float pos = GetItemPos(mItemList[0].ItemIndex);
                
                float pos1 = mItemList[0].Position.X;
                float d = pos - pos1;
                float curX = pos;
                for (int i = 0; i < count; ++i)
                {
                    LoopListViewItem2 item = mItemList[i];
                    item.Position = new Vector2(curX, item.StartPosOffset);
                    curX = curX + item.GetSize().X + item.Padding;
                }
                if (d != 0)
                {
                    Vector2 p = mContainerTrans.Position;
                    p.X = p.X - d;
                    mContainerTrans.Position = p;
                }

            }
            else if (mArrangeType == ListItemArrangeType.RightToLeft)
            {
                float pos = -GetItemPos(mItemList[0].ItemIndex);
                
                float pos1 = mItemList[0].Position.X;
                float d = pos - pos1;
                float curX = pos;
                for (int i = 0; i < count; ++i)
                {
                    LoopListViewItem2 item = mItemList[i];
                    item.Position = new Vector2(curX, item.StartPosOffset);
                    curX = curX - item.GetSize().X - item.Padding;
                }
                if (d != 0)
                {
                    Vector2 p = mContainerTrans.Position;
                    p.X = p.X - d;
                    mContainerTrans.Position = p;
                }

            }

        }
        void UpdateContentSize()
        {
            float size = GetContentPanelSize();
            if (mIsVertList)
            {
                if(mContainerTrans.GetSize().Y != size)
                {
                    mContainerTrans.SetCustomMinimumSize(new Vector2(mContainerTrans.GetSize().X, size));
                }
            }
            else
            {
                if(mContainerTrans.GetSize().X != size)
                {
                    mContainerTrans.SetCustomMinimumSize(new Vector2(size, mContainerTrans.GetSize().Y));
                }
            }
        }
    }

}
