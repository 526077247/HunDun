using System;
using System.Collections.Generic;
using Godot;
namespace SuperScrollView
{
    public class LoopGridViewSettingParam
    {
        public Vector2? mItemSize = null;
        public Vector4? mPadding = null;
        public Vector2? mItemPadding = null;
        public GridFixedType? mGridFixedType = null;
        public int? mFixedRowOrColumnCount = null;
    }
    
    public class GridViewItemPrefabConfData
    {
        public PackedScene mItemPrefab;
        public Control mItemChild;
    }

     public partial class LoopGridView : ScrollContainer
     {
         class ItemRangeData
         {
             public int mMaxRow;
             public int mMinRow;
             public int mMaxColumn;
             public int mMinColumn;
             public Vector2 mCheckedPosition;
         }
         

         Dictionary<string, GridItemPool> mItemPoolDict = new Dictionary<string, GridItemPool>();
         List<GridItemPool> mItemPoolList = new List<GridItemPool>();

         List<GridViewItemPrefabConfData> mItemPrefabDataList = new List<GridViewItemPrefabConfData>();


         private GridItemArrangeType mArrangeType = GridItemArrangeType.TopLeftToBottomRight;
         public GridItemArrangeType ArrangeType { get { return mArrangeType; } set { mArrangeType = value; } }
         
         Control mContainerTrans;
         Control mScrollRectTransform = null;
         Control mViewPortRectTransform = null;
         int mItemTotalCount = 0;

         int mFixedRowOrColumnCount = 1;

         Vector4 mPadding = new Vector4();
 
         Vector2 mItemPadding = Vector2.Zero;

         Vector2 mItemSize = Vector2.Zero;

         Vector2 mItemRecycleDistance = new Vector2(50,50);
         Vector2 mItemSizeWithPadding = Vector2.Zero;
         Vector2 mStartPadding;
         Vector2 mEndPadding;
         System.Func<LoopGridView,int,int,int, LoopGridViewItem> mOnGetItemByRowColumn;
         List<GridItemGroup> mItemGroupObjPool = new List<GridItemGroup>();

         //if GridFixedType is GridFixedType.ColumnCountFixed, then the GridItemGroup is one row of the GridView
         //if GridFixedType is GridFixedType.RowCountFixed, then the GridItemGroup is one column of the GridView
         //so mItemGroupList is current all shown rows or columns
         List<GridItemGroup> mItemGroupList = new List<GridItemGroup>();

         bool mIsDraging = false;
         int mRowCount = 0;
         int mColumnCount = 0;
         // public System.Action<PointerEventData> mOnBeginDragAction = null;
         // public System.Action<PointerEventData> mOnDragingAction = null;
         // public System.Action<PointerEventData> mOnEndDragAction = null;
         float mSmoothDumpVel = 0;
         
         GridFixedType mGridFixedType = GridFixedType.ColumnCountFixed;
         
         bool mListViewInited = false;
         int mListUpdateCheckFrameCount = 0;
         ItemRangeData mCurFrameItemRangeData = new ItemRangeData();
         int mNeedCheckContentPosLeftCount = 1;
         

         public List<GridViewItemPrefabConfData> ItemPrefabDataList
         {
             get
             {
                 return mItemPrefabDataList;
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

         public float ViewPortWidth
         {
             get { return mViewPortRectTransform.GetSize().X; }
         }

         public float ViewPortHeight
         {
             get { return mViewPortRectTransform.GetSize().Y; }
         }
         

         public bool IsDraging
         {
             get
             {
                 return mIsDraging;
             }
         }
         

         public Vector2 ItemSize
         {
             get
             {
                 return mItemSize;
             }
             set
             {
                 SetItemSize(value);
             }
         }

         public Vector2 ItemPadding
         {
             get
             {
                 return mItemPadding;
             }
             set
             {
                 SetItemPadding(value);
             }
         }

         public Vector2 ItemSizeWithPadding
         {
             get
             {
                 return mItemSizeWithPadding;
             }
         }
         public Vector4 Padding
         {
             get
             {
                 return mPadding;
             }
             set
             {
                 SetPadding(value);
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
                         mItemPrefabDataList.Add(new GridViewItemPrefabConfData() {mItemPrefab = prefab});
                     }
                     else
                     {
                         var path = items[i].As<NodePath>();
                         if (!string.IsNullOrEmpty(path))
                         {
                             var child = GetNode<Control>(path);
                             if (child != null)
                             {
                                 mItemPrefabDataList.Add(new GridViewItemPrefabConfData() {mItemChild = child});
                             }
                             else
                             {
                                 GD.PushError(path + " not Control");
                             }
                         }
                     }
                 }
             }
             else
             {
                 GD.PushError("Items not found");
             }

             if (HasMeta("ItemSize"))
             {
                 mItemSize = GetMeta("ItemSize").AsVector2();
             }

             if (HasMeta("FixedRowOrColumnCount"))
             {
                 mFixedRowOrColumnCount = GetMeta("FixedRowOrColumnCount").AsInt32();
             }
             if (HasMeta("GridFixedType"))
             {
                 mGridFixedType = (GridFixedType)GetMeta("GridFixedType").AsInt32();
             }
             if (HasMeta("GridItemArrangeType"))
             {
                 ArrangeType = (GridItemArrangeType)GetMeta("GridItemArrangeType").AsInt32();
             }
             
         }

         public GridViewItemPrefabConfData GetItemPrefabConfData(string prefabName)
         {
             foreach (GridViewItemPrefabConfData data in mItemPrefabDataList)
             {
                 if (data.mItemPrefab == null && data.mItemChild == null)
                 {
                     GD.PushError("A item prefab is null ");
                     continue;
                 }

                 if (data.mItemPrefab != null)
                 {
                     if (prefabName == data.mItemPrefab.GetName())
                     {
                         return data;
                     }
                 }
                 if (data.mItemChild != null)
                 {
                     if (prefabName == data.mItemChild.GetName())
                     {
                         return data;
                     }
                 }

             }
             return null;
         }

         /*
         LoopGridView method is to initiate the LoopGridView component. There are 4 parameters:
         itemTotalCount: the total item count in the GridView, this parameter must be set a value >=0 , then the ItemIndex can be from 0 to itemTotalCount -1.
         onGetItemByRowColumn: when a item is getting in the ScrollRect viewport, and this Action will be called with the item' index and the row and column index as the parameters, to let you create the item and update its content.
         settingParam: You can use this parameter to override the values in the Inspector Setting
         */
         public void InitGridView(int itemTotalCount, 
             System.Func<LoopGridView,int,int,int, LoopGridViewItem> onGetItemByRowColumn, 
             LoopGridViewSettingParam settingParam = null)
         {
             if (mListViewInited == true)
             {
                 GD.PushError("LoopGridView.InitListView method can be called only once.");
                 return;
             }
             mListViewInited = true;
             if (itemTotalCount < 0)
             {
                 GD.PushError("itemTotalCount is  < 0");
                 itemTotalCount = 0;
             }
             if(settingParam != null)
             {
                 UpdateFromSettingParam(settingParam);
             }
       
             mScrollRectTransform = this;
             mContainerTrans = this.GetChild(0) as Control;
             mViewPortRectTransform = this;

             if (this.HorizontalScrollMode == ScrollMode.Auto || this.HorizontalScrollMode == ScrollMode.Reserve)
             {
                 GD.PushError("ScrollRect.horizontalScrollbarVisibility cannot be set to AutoHideAndExpandViewport");
             }
             if (this.VerticalScrollMode == ScrollMode.Auto || this.VerticalScrollMode == ScrollMode.Reserve)
             {
                 GD.PushError("ScrollRect.verticalScrollbarVisibility cannot be set to AutoHideAndExpandViewport");
             }
   
             AdjustItemAnchorAndPivot(mContainerTrans);
             InitItemPool();
             mOnGetItemByRowColumn = onGetItemByRowColumn;
             mNeedCheckContentPosLeftCount = 4;
  
             mItemTotalCount = itemTotalCount;
             UpdateAllGridSetting();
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
             mOnGetItemByRowColumn = null;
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
         This method may use to set the item total count of the GridView at runtime. 
         this parameter must be set a value >=0 , and the ItemIndex can be from 0 to itemCount -1.  
         If resetPos is set false, then the ScrollRect’s content position will not changed after this method finished.
         */
         public void SetListItemCount(int itemCount, bool resetPos = true)
         {
             if(itemCount < 0)
             {
                 return;
             }
             if(itemCount == mItemTotalCount)
             {
                 return;
             }
      
             mItemTotalCount = itemCount;
             UpdateColumnRowCount();
             UpdateContentSize();
             ForceToCheckContentPos();
             if (mItemTotalCount == 0)
             {
                 RecycleAllItem();
                 ClearAllTmpRecycledItem();
                 return;
             }
             VaildAndSetContainerPos();
             UpdateGridViewContent();
             ClearAllTmpRecycledItem();
             if (resetPos)
             {
                 MovePanelToItemByRowColumn(0,0);
                 return;
             }
         }

        //fetch or create a new item form the item pool.
         public LoopGridViewItem NewListViewItem(string itemPrefabName, int? index = null)
         {
             GridItemPool pool = null;
             if (mItemPoolDict.TryGetValue(itemPrefabName, out pool) == false)
             {
                 return null;
             }
             LoopGridViewItem item = pool.GetItem(index);
             Control rf = item;
             rf.Reparent(mContainerTrans);
             rf.Scale = Vector2.One;
             rf.Position = Vector2.One;
             rf.Rotation = 0;
             item.ParentGridView = this;
             return item;
         }


         /*
         To update a item by itemIndex.if the itemIndex-th item is not visible, then this method will do nothing.
         Otherwise this method will call RefreshItemByRowColumn to do real work.
         */
         public void RefreshItemByItemIndex(int itemIndex)
         {
             if(itemIndex < 0 || itemIndex >= ItemTotalCount)
             {
                 return;
             }
             int count = mItemGroupList.Count;
             if (count == 0)
             {
                 return;
             }
             RowColumnPair val = GetRowColumnByItemIndex(itemIndex);
             RefreshItemByRowColumn(val.mRow, val.mColumn);
         }


         /*
         To update a item by (row,column).if the item is not visible, then this method will do nothing.
         Otherwise this method will call mOnGetItemByRowColumn(row,column) to get a new updated item. 
         */
         public void RefreshItemByRowColumn(int row,int column)
         {
             int count = mItemGroupList.Count;
             if (count == 0)
             {
                 return;
             }
             if (mGridFixedType == GridFixedType.ColumnCountFixed)
             {
                 GridItemGroup group = GetShownGroup(row);
                 if (group == null)
                 {
                     return;
                 }
                 LoopGridViewItem curItem = group.GetItemByColumn(column);
                 if(curItem == null)
                 {
                     return;
                 }
                 LoopGridViewItem newItem = GetNewItemByRowColumn(row, column);
                 if (newItem == null)
                 {
                     return;
                 }
                 Vector2 pos = curItem.Position;
                 group.ReplaceItem(curItem, newItem);
                 RecycleItemTmp(curItem);
                 newItem.Position = pos;
                 ClearAllTmpRecycledItem();
             }
             else
             {
                 GridItemGroup group = GetShownGroup(column);
                 if (group == null)
                 {
                     return;
                 }
                 LoopGridViewItem curItem = group.GetItemByRow(row);
                 if (curItem == null)
                 {
                     return;
                 }
                 LoopGridViewItem newItem = GetNewItemByRowColumn(row, column);
                 if (newItem == null)
                 {
                     return;
                 }
                 Vector2 pos = curItem.Position;
                 group.ReplaceItem(curItem, newItem);
                 RecycleItemTmp(curItem);
                 newItem.Position = pos;
                 ClearAllTmpRecycledItem();
             }
         }

         //force to refresh the mCurFrameItemRangeData that what items should be shown in viewport.
         public void ForceToCheckContentPos()
         {
             if (mNeedCheckContentPosLeftCount <= 0)
             {
                 mNeedCheckContentPosLeftCount = 1;
             }
         }

         /*
         This method will move the panel's position to ( the position of itemIndex'th item + offset ).
         */
         public void MovePanelToItemByIndex(int itemIndex, float offsetX = 0, float offsetY = 0)
         {
             if(ItemTotalCount == 0)
             {
                 return;
             }
             if(itemIndex >= ItemTotalCount)
             {
                 itemIndex = ItemTotalCount - 1;
             }
             if (itemIndex < 0)
             {
                 itemIndex = 0;
             }
             RowColumnPair val = GetRowColumnByItemIndex(itemIndex);
             MovePanelToItemByRowColumn(val.mRow, val.mColumn, offsetX, offsetY);
         }

         /*
         This method will move the panel's position to ( the position of (row,column) item + offset ).
         */
         public void MovePanelToItemByRowColumn(int row,int column, float offsetX = 0,float offsetY = 0)
         {
             if (mItemTotalCount == 0)
             {
                 return;
             }
             Vector2 itemPos = GetItemPos(row, column);
             Vector2 pos = mContainerTrans.Position;
             if (this.HorizontalScrollMode != ScrollMode.Disabled)
             {
                 float maxCanMoveX = Mathf.Max(ContainerTrans.GetSize().X - ViewPortWidth, 0);
                 if(maxCanMoveX > 0)
                 {
                     float x = -itemPos.X + offsetX;
                     x = Mathf.Min(Mathf.Abs(x), maxCanMoveX) * Mathf.Sign(x);
                     pos.X = x;
                 } 
             }
             if(this.VerticalScrollMode != ScrollMode.Disabled)
             {
                 float maxCanMoveY = Mathf.Max(ContainerTrans.GetSize().Y - ViewPortHeight, 0);
                 if(maxCanMoveY > 0)
                 {
                     float y = -itemPos.Y + offsetY;
                     y = Mathf.Min(Mathf.Abs(y), maxCanMoveY) * Mathf.Sign(y);
                     pos.Y = y;
                 }
             }
             if(pos != mContainerTrans.Position)
             {
                 mContainerTrans.Position = pos;
             }
             VaildAndSetContainerPos();
             ForceToCheckContentPos();
         }

         //update all visible items.
         public void RefreshAllShownItem()
         {
             int count = mItemGroupList.Count;
             if (count == 0)
             {
                 return;
             }
             ForceToCheckContentPos();
             RecycleAllItem();
             UpdateGridViewContent();
         }


         // public virtual void OnBeginDrag(PointerEventData eventData)
         // {
         //     if (eventData.button != PointerEventData.InputButton.Left)
         //     {
         //         return;
         //     }
         //     mIsDraging = true;
         //     if (mOnBeginDragAction != null)
         //     {
         //         mOnBeginDragAction(eventData);
         //     }
         // }
         //
         // public virtual void OnEndDrag(PointerEventData eventData)
         // {
         //     if (eventData.button != PointerEventData.InputButton.Left)
         //     {
         //         return;
         //     }
         //     mIsDraging = false;
         //     if (mOnEndDragAction != null)
         //     {
         //         mOnEndDragAction(eventData);
         //     }
         // }
         //
         // public virtual void OnDrag(PointerEventData eventData)
         // {
         //     if (eventData.button != PointerEventData.InputButton.Left)
         //     {
         //         return;
         //     }
         //     if (mOnDragingAction != null)
         //     {
         //         mOnDragingAction(eventData);
         //     }
         // }


         public int GetItemIndexByRowColumn(int row, int column)
         {
             if (mGridFixedType == GridFixedType.ColumnCountFixed)
             {
                 return row * mFixedRowOrColumnCount + column;
             }
             else
             {
                 return column * mFixedRowOrColumnCount + row;
             }
         }


         public RowColumnPair GetRowColumnByItemIndex(int itemIndex)
         {
             if(itemIndex < 0)
             {
                 itemIndex = 0;
             }
             if (mGridFixedType == GridFixedType.ColumnCountFixed)
             {
                 int row = itemIndex / mFixedRowOrColumnCount;
                 int column = itemIndex % mFixedRowOrColumnCount;
                 return new RowColumnPair(row, column);
             }
             else
             {
                 int column = itemIndex / mFixedRowOrColumnCount;
                 int row = itemIndex % mFixedRowOrColumnCount;
                 return new RowColumnPair(row, column);
             }
         }


         public Vector2 GetItemAbsPos(int row, int column)
         {
             float x = mStartPadding.X + column * mItemSizeWithPadding.X;
             float y = mStartPadding.Y + row * mItemSizeWithPadding.Y;
             return new Vector2(x, y);
         }


         public Vector2 GetItemPos(int row, int column)
         {
             Vector2 absPos = GetItemAbsPos(row, column);
             float x = absPos.X;
             float y = absPos.Y;
             if (ArrangeType == GridItemArrangeType.TopLeftToBottomRight)
             {
                 return new Vector2(x, y);
             }
             else if (ArrangeType == GridItemArrangeType.BottomLeftToTopRight)
             {
                 return new Vector2(x, -y);
             }
             else if (ArrangeType == GridItemArrangeType.TopRightToBottomLeft)
             {
                 return new Vector2(-x, y);
             }
             else if (ArrangeType == GridItemArrangeType.BottomRightToTopLeft)
             {
                 return new Vector2(-x, -y);
             }
             return Vector2.Zero;
         }

         //get the shown item of itemIndex, if this item is not shown,then return null.
         public LoopGridViewItem GetShownItemByItemIndex(int itemIndex)
         {
             if(itemIndex < 0 || itemIndex >= ItemTotalCount)
             {
                 return null;
             }
             if(mItemGroupList.Count == 0)
             {
                 return null;
             }
             RowColumnPair val = GetRowColumnByItemIndex(itemIndex);
             return GetShownItemByRowColumn(val.mRow, val.mColumn);
         }

         //get the shown item of (row, column), if this item is not shown,then return null.
         public LoopGridViewItem GetShownItemByRowColumn(int row, int column)
         {
             if (mItemGroupList.Count == 0)
             {
                 return null;
             }
             if (mGridFixedType == GridFixedType.ColumnCountFixed)
             {
                 GridItemGroup group = GetShownGroup(row);
                 if (group == null)
                 {
                     return null;
                 }
                 return group.GetItemByColumn(column);
             }
             else
             {
                 GridItemGroup group = GetShownGroup(column);
                 if (group == null)
                 {
                     return null;
                 }
                 return group.GetItemByRow(row);
             }
         }

         public void UpdateAllGridSetting()
         {
             UpdateStartEndPadding();
             UpdateItemSize();
             UpdateColumnRowCount();
             UpdateContentSize();
             ForceToCheckContentPos();
         }

         //set mGridFixedType and mFixedRowOrColumnCount at runtime
         public void SetGridFixedGroupCount(GridFixedType fixedType,int count)
         {
             if(mGridFixedType == fixedType && mFixedRowOrColumnCount == count)
             {
                 return;
             }
             mGridFixedType = fixedType;
             mFixedRowOrColumnCount = count;
             UpdateColumnRowCount();
             UpdateContentSize();
             if (mItemGroupList.Count == 0)
             {
                 return;
             }
             RecycleAllItem();
             ForceToCheckContentPos();
         }
         //change item size at runtime
         public void SetItemSize(Vector2 newSize)
         {
             if (newSize == mItemSize)
             {
                 return;
             }
             mItemSize = newSize;
             UpdateItemSize();
             UpdateContentSize();
             if (mItemGroupList.Count == 0)
             {
                 return;
             }
             RecycleAllItem();
             ForceToCheckContentPos();
         }
         //change item padding at runtime
         public void SetItemPadding(Vector2 newPadding)
         {
             if (newPadding == mItemPadding)
             {
                 return;
             }
             mItemPadding = newPadding;
             UpdateItemSize();
             UpdateContentSize();
             if (mItemGroupList.Count == 0)
             {
                 return;
             }
             RecycleAllItem();
             ForceToCheckContentPos();
         }
         //change padding at runtime
         public void SetPadding(Vector4 newPadding)
         {
             if (newPadding == mPadding)
             {
                 return;
             }
             mPadding = newPadding;
             UpdateStartEndPadding();
             UpdateContentSize();
             if (mItemGroupList.Count == 0)
             {
                 return;
             }
             RecycleAllItem();
             ForceToCheckContentPos();
         }


         public void UpdateContentSize()
         {
             float width = mStartPadding.X + mColumnCount * mItemSizeWithPadding.X - mItemPadding.X + mEndPadding.X;
             float height = mStartPadding.Y + mRowCount * mItemSizeWithPadding.Y - mItemPadding.Y + mEndPadding.Y;
             if (mContainerTrans.GetSize().Y != height || mContainerTrans.GetSize().X != width)
             {
                 mContainerTrans.SetCustomMinimumSize(new Vector2(width,height));
             }
         }
         
         public void VaildAndSetContainerPos()
         {
             Vector2 pos = mContainerTrans.Position;
             mContainerTrans.Position = GetContainerVaildPos(pos.X, pos.Y);
         }

         public void ClearAllTmpRecycledItem()
         {
             int count = mItemPoolList.Count;
             for (int i = 0; i < count; ++i)
             {
                 mItemPoolList[i].ClearTmpRecycledItem();
             }
         }


         public void RecycleAllItem()
         {
             foreach (GridItemGroup group in mItemGroupList)
             {
                 RecycleItemGroupTmp(group);
             }
             mItemGroupList.Clear();
         }

         public void UpdateGridViewContent()
         {
             mListUpdateCheckFrameCount++;
             if (mItemTotalCount == 0)
             {
                 if (mItemGroupList.Count > 0)
                 {
                     RecycleAllItem();
                 }
                 return;
             }
             UpdateCurFrameItemRangeData();
             if (mGridFixedType == GridFixedType.ColumnCountFixed)
             {
                 int groupCount = mItemGroupList.Count;
                 int minRow = mCurFrameItemRangeData.mMinRow;
                 int maxRow = mCurFrameItemRangeData.mMaxRow;
                 for (int i = groupCount - 1; i >= 0; --i)
                 {
                     GridItemGroup group = mItemGroupList[i];
                     if (group.GroupIndex < minRow || group.GroupIndex > maxRow)
                     {
                         RecycleItemGroupTmp(group);
                         mItemGroupList.RemoveAt(i);
                     }
                 }
                 if (mItemGroupList.Count == 0)
                 {
                     GridItemGroup group = CreateItemGroup(minRow);
                     mItemGroupList.Add(group);
                 }
                 while (mItemGroupList[0].GroupIndex > minRow)
                 {
                     GridItemGroup group = CreateItemGroup(mItemGroupList[0].GroupIndex - 1);
                     mItemGroupList.Insert(0, group);
                 }
                 while (mItemGroupList[mItemGroupList.Count - 1].GroupIndex < maxRow)
                 {
                     GridItemGroup group = CreateItemGroup(mItemGroupList[mItemGroupList.Count - 1].GroupIndex + 1);
                     mItemGroupList.Add(group);
                 }
                 int count = mItemGroupList.Count;
                 for (int i = 0; i < count; ++i)
                 {
                     UpdateRowItemGroupForRecycleAndNew(mItemGroupList[i]);
                 }
             }
             else
             {
                 int groupCount = mItemGroupList.Count;
                 int minColumn = mCurFrameItemRangeData.mMinColumn;
                 int maxColumn = mCurFrameItemRangeData.mMaxColumn;
                 for (int i = groupCount - 1; i >= 0; --i)
                 {
                     GridItemGroup group = mItemGroupList[i];
                     if (group.GroupIndex < minColumn || group.GroupIndex > maxColumn)
                     {
                         RecycleItemGroupTmp(group);
                         mItemGroupList.RemoveAt(i);
                     }
                 }
                 if (mItemGroupList.Count == 0)
                 {
                     GridItemGroup group = CreateItemGroup(minColumn);
                     mItemGroupList.Add(group);
                 }
                 while (mItemGroupList[0].GroupIndex > minColumn)
                 {
                     GridItemGroup group = CreateItemGroup(mItemGroupList[0].GroupIndex - 1);
                     mItemGroupList.Insert(0, group);
                 }
                 while (mItemGroupList[mItemGroupList.Count - 1].GroupIndex < maxColumn)
                 {
                     GridItemGroup group = CreateItemGroup(mItemGroupList[mItemGroupList.Count - 1].GroupIndex + 1);
                     mItemGroupList.Add(group);
                 }
                 int count = mItemGroupList.Count;
                 for (int i = 0; i < count; ++i)
                 {
                     UpdateColumnItemGroupForRecycleAndNew(mItemGroupList[i]);
                 }
             }
         }

         public void UpdateStartEndPadding()
         {
             if (ArrangeType == GridItemArrangeType.TopLeftToBottomRight)
             {
                 mStartPadding.X = mPadding.X;//left
                 mStartPadding.Y = mPadding.Y;//top
                 mEndPadding.X = mPadding.Z;//right
                 mEndPadding.Y = mPadding.W;//bottom
             }
             else if (ArrangeType == GridItemArrangeType.BottomLeftToTopRight)
             {
                 mStartPadding.X = mPadding.X;
                 mStartPadding.Y = mPadding.W;
                 mEndPadding.X = mPadding.Z;
                 mEndPadding.Y = mPadding.Y;
             }
             else if (ArrangeType == GridItemArrangeType.TopRightToBottomLeft)
             {
                 mStartPadding.X = mPadding.Z;
                 mStartPadding.Y = mPadding.Y;
                 mEndPadding.X = mPadding.X;
                 mEndPadding.Y = mPadding.W;
             }
             else if (ArrangeType == GridItemArrangeType.BottomRightToTopLeft)
             {
                 mStartPadding.X = mPadding.Z;
                 mStartPadding.Y = mPadding.W;
                 mEndPadding.X = mPadding.X;
                 mEndPadding.Y = mPadding.Y;
             }
         }


         public void UpdateItemSize()
         {
             if (mItemSize.X > 0f && mItemSize.Y > 0f)
             {
                 mItemSizeWithPadding = mItemSize + mItemPadding;
                 return;
             }
             do
             {
                 if (mItemPrefabDataList.Count == 0)
                 {
                     break;
                 }
                 var obj = mItemPrefabDataList[0].mItemChild;
                 if (obj == null)
                 {
                     var prefab = mItemPrefabDataList[0].mItemPrefab;
                     if (prefab == null)
                     {
                         break;
                     }

                     obj = prefab.Instantiate<Control>();
                     mItemSize = obj.GetSize();
                     obj.QueueFree();
                 }
                 else
                 {
                     mItemSize = obj.GetSize();
                 }
                 mItemSizeWithPadding = mItemSize + mItemPadding;

             } while (false);

             if (mItemSize.X <= 0 || mItemSize.Y <= 0)
             {
                 GD.PushError("Error, ItemSize is invaild.");
             }

         }

         public void UpdateColumnRowCount()
         {
             if (mGridFixedType == GridFixedType.ColumnCountFixed)
             {
                 mColumnCount = mFixedRowOrColumnCount;
                 mRowCount = mItemTotalCount / mColumnCount;
                 if (mItemTotalCount % mColumnCount > 0)
                 {
                     mRowCount++;
                 }
                 if (mItemTotalCount <= mColumnCount)
                 {
                     mColumnCount = mItemTotalCount;
                 }
             }
             else
             {
                 mRowCount = mFixedRowOrColumnCount;
                 mColumnCount = mItemTotalCount / mRowCount;
                 if (mItemTotalCount % mRowCount > 0)
                 {
                     mColumnCount++;
                 }
                 if (mItemTotalCount <= mRowCount)
                 {
                     mRowCount = mItemTotalCount;
                 }
             }
         }
         
         void RecycleItemGroupTmp(GridItemGroup group)
         {
             if (group == null)
             {
                 return;
             }
             while(group.First != null)
             {
                 LoopGridViewItem item = group.RemoveFirst();
                 RecycleItemTmp(item);
             }
             group.Clear();
             RecycleOneItemGroupObj(group);
         }
         

         void RecycleItemTmp(LoopGridViewItem item)
         {
             if (item == null)
             {
                 return;
             }
             if (string.IsNullOrEmpty(item.ItemPrefabName))
             {
                 return;
             }
             GridItemPool pool = null;
             if (mItemPoolDict.TryGetValue(item.ItemPrefabName, out pool) == false)
             {
                 return;
             }
             pool.RecycleItem(item);

         }
         
         void AdjustItemAnchorAndPivot(Control rtf)
         {
             if (ArrangeType == GridItemArrangeType.TopLeftToBottomRight)
             {
                 // rtf.PivotOffset = new Vector2(0, 1);
                 rtf.SetAnchorsPreset(LayoutPreset.TopLeft);
             }
             else if (ArrangeType == GridItemArrangeType.BottomLeftToTopRight)
             {
                 rtf.SetAnchorsPreset(LayoutPreset.BottomLeft);
                 // rtf.PivotOffset = new Vector2(0, 0);
             }
             else if (ArrangeType == GridItemArrangeType.TopRightToBottomLeft)
             {
                 rtf.SetAnchorsPreset(LayoutPreset.TopRight);
                 // rtf.PivotOffset = new Vector2(1, 1);
             }
             else if (ArrangeType == GridItemArrangeType.BottomRightToTopLeft)
             {
                 rtf.SetAnchorsPreset(LayoutPreset.BottomRight);
                 // rtf.PivotOffset = new Vector2(1, 0);
             }
         }
         

         void InitItemPool()
         {
             foreach (GridViewItemPrefabConfData data in mItemPrefabDataList)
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

                 GridItemPool pool;
                 if (data.mItemChild != null)
                 {
                     AdjustItemAnchorAndPivot(data.mItemChild);
                     LoopGridViewItem tItem = data.mItemChild as LoopGridViewItem;
                     if (tItem == null)
                     {
                         GD.PushError("A item prefab with name " + prefabName + " don't has LoopGridViewItem script!");
                         continue;
                     }
                     pool = new GridItemPool();
                     pool.Init(data.mItemChild, 0, mContainerTrans);
                 }
                 else
                 {
                     CSharpScript script = data.mItemPrefab.GetScript().As<CSharpScript>();
                     if (script == null || !script.GetName().Contains("LoopGridViewItem"))
                     {
                         GD.PushError("A item prefab with name " + prefabName + " don't has LoopGridViewItem script!");
                         continue;
                     }
                     pool = new GridItemPool();
                     pool.Init(data.mItemPrefab, 0, mContainerTrans);
                 }
                 mItemPoolDict.Add(prefabName, pool);
                 mItemPoolList.Add(pool);
             }
         }


         LoopGridViewItem GetNewItemByRowColumn(int row,int column)
         {
             int itemIndex = GetItemIndexByRowColumn(row, column);
             if(itemIndex < 0 || itemIndex >= ItemTotalCount)
             {
                 return null;
             }
             LoopGridViewItem newItem = mOnGetItemByRowColumn(this,itemIndex,row,column);
             if (newItem == null)
             {
                 return null;
             }
             AdjustItemAnchorAndPivot(newItem);
             newItem.NextItem = null;
             newItem.PrevItem = null;
             newItem.Row = row;
             newItem.Column = column;
             newItem.ItemIndex = itemIndex;
             newItem.ItemCreatedCheckFrameCount = mListUpdateCheckFrameCount;
             return newItem;
         }


         RowColumnPair GetCeilItemRowColumnAtGivenAbsPos(float ax,float ay)
         {
             ax = Mathf.Abs(ax);
             ay = Mathf.Abs(ay);
             int row = Mathf.CeilToInt((ay - mStartPadding.Y) / mItemSizeWithPadding.Y)-1;
             int column = Mathf.CeilToInt((ax - mStartPadding.X) / mItemSizeWithPadding.X)-1;
             if(row < 0)
             {
                 row = 0;
             }
             if(row >= mRowCount)
             {
                 row = mRowCount - 1;
             }
             if(column < 0)
             {
                 column = 0;
             }
             if(column >= mColumnCount)
             {
                 column = mColumnCount - 1;
             }
             return new RowColumnPair(row,column);
         }

         public override void _Process(double delta)
         {
             base._Process(delta);
             if(mListViewInited == false)
             {
                 return;
             }
             UpdateGridViewContent();
             ClearAllTmpRecycledItem();
         }

         GridItemGroup CreateItemGroup(int groupIndex)
         {
             GridItemGroup ret = GetOneItemGroupObj();
             ret.GroupIndex = groupIndex;
             return ret;
         }
         Vector2 GetContainerMovedDistance()
         {
             Vector2 pos = GetContainerVaildPos(ContainerTrans.Position.X, ContainerTrans.Position.Y);
             return new Vector2(Mathf.Abs(pos.X), Mathf.Abs(pos.Y));
         }


         Vector2 GetContainerVaildPos(float curX, float curY)
         {
             float maxCanMoveX = Mathf.Max(ContainerTrans.GetSize().X - ViewPortWidth, 0);
             float maxCanMoveY = Mathf.Max(ContainerTrans.GetSize().Y - ViewPortHeight, 0);
             if (mArrangeType == GridItemArrangeType.TopLeftToBottomRight)
             {
                 curX = Mathf.Clamp(curX, -maxCanMoveX, 0);
                 curY = Mathf.Clamp(curY, -maxCanMoveY, 0);
             }
             else if (mArrangeType == GridItemArrangeType.BottomLeftToTopRight)
             {
                 curX = Mathf.Clamp(curX, -maxCanMoveX, 0);
                 curY = Mathf.Clamp(curY, 0, maxCanMoveY);
             }
             else if (mArrangeType == GridItemArrangeType.BottomRightToTopLeft)
             {
                 curX = Mathf.Clamp(curX, 0, maxCanMoveX);
                 curY = Mathf.Clamp(curY, 0, maxCanMoveY);

             }
             else if (mArrangeType == GridItemArrangeType.TopRightToBottomLeft)
             {
                 curX = Mathf.Clamp(curX, 0, maxCanMoveX);
                 curY = Mathf.Clamp(curY, -maxCanMoveY, 0);
             }

             return new Vector2(curX, curY);
         }


         void UpdateCurFrameItemRangeData()
         {
             Vector2 distVector2 = GetContainerMovedDistance();
             if (mNeedCheckContentPosLeftCount <= 0 && mCurFrameItemRangeData.mCheckedPosition == distVector2)
             {
                return;
             }
             if (mNeedCheckContentPosLeftCount > 0)
             {
                 mNeedCheckContentPosLeftCount--;
             }
             float distX = distVector2.X - mItemRecycleDistance.X;
             float distY = distVector2.Y - mItemRecycleDistance.Y;
             if(distX < 0)
             {
                 distX = 0;
             }
             if(distY < 0)
             {
                 distY = 0;
             }
             RowColumnPair val = GetCeilItemRowColumnAtGivenAbsPos(distX, distY);
             mCurFrameItemRangeData.mMinColumn = val.mColumn;
             mCurFrameItemRangeData.mMinRow = val.mRow;
             distX = distVector2.X + mItemRecycleDistance.X + ViewPortWidth;
             distY = distVector2.Y + mItemRecycleDistance.Y + ViewPortHeight;
             var t = ((distY - mStartPadding.Y) / mItemSizeWithPadding.Y) -1;
             val = GetCeilItemRowColumnAtGivenAbsPos(distX, distY);
             mCurFrameItemRangeData.mMaxColumn = val.mColumn; 
             mCurFrameItemRangeData.mMaxRow = val.mRow;
             mCurFrameItemRangeData.mCheckedPosition = distVector2;
         }

        


         void UpdateRowItemGroupForRecycleAndNew(GridItemGroup group)
         {
             int minColumn = mCurFrameItemRangeData.mMinColumn;
             int maxColumn = mCurFrameItemRangeData.mMaxColumn;
             int row = group.GroupIndex;
             while(group.First != null && group.First.Column < minColumn)
             {
                 RecycleItemTmp(group.RemoveFirst());
             }
             while (group.Last != null && ( ( group.Last.Column > maxColumn ) || ( group.Last.ItemIndex >= ItemTotalCount ) ) )
             {
                 RecycleItemTmp(group.RemoveLast());
             }
             if(group.First == null)
             {
                 LoopGridViewItem item = GetNewItemByRowColumn(row, minColumn);
                 if(item == null)
                 {
                     return;
                 }
                 item.SetPosition(GetItemPos(item.Row, item.Column));
                 group.AddFirst(item);
             }
             while (group.First.Column > minColumn)
             {
                 LoopGridViewItem item = GetNewItemByRowColumn(row, group.First.Column-1);
                 if (item == null)
                 {
                     break;
                 }
                 item.SetPosition(GetItemPos(item.Row, item.Column));

                 group.AddFirst(item);
             }
             while (group.Last.Column < maxColumn)
             {
                 LoopGridViewItem item = GetNewItemByRowColumn(row, group.Last.Column + 1);
                 if (item == null)
                 {
                     break;
                 }
                 item.SetPosition(GetItemPos(item.Row, item.Column));

                 group.AddLast(item);
             }
         }

         void UpdateColumnItemGroupForRecycleAndNew(GridItemGroup group)
         {
             int minRow = mCurFrameItemRangeData.mMinRow;
             int maxRow = mCurFrameItemRangeData.mMaxRow;
             int column = group.GroupIndex;
             while (group.First != null && group.First.Row < minRow)
             {
                 RecycleItemTmp(group.RemoveFirst());
             }
             while (group.Last != null && ( ( group.Last.Row > maxRow )|| (group.Last.ItemIndex >= ItemTotalCount)) )
             {
                 RecycleItemTmp(group.RemoveLast());
             }
             if (group.First == null)
             {
                 LoopGridViewItem item = GetNewItemByRowColumn(minRow, column);
                 if (item == null)
                 {
                     return;
                 }
                 item.SetPosition(GetItemPos(item.Row, item.Column));
                 group.AddFirst(item);
             }
             while (group.First.Row > minRow)
             {
                 LoopGridViewItem item = GetNewItemByRowColumn(group.First.Row - 1, column);
                 if (item == null)
                 {
                     break;
                 }
                 item.SetPosition(GetItemPos(item.Row, item.Column));

                 group.AddFirst(item);
             }
             while (group.Last.Row < maxRow)
             {
                 LoopGridViewItem item = GetNewItemByRowColumn(group.Last.Row + 1,column );
                 if (item == null)
                 {
                     break;
                 }
                 item.SetPosition(GetItemPos(item.Row, item.Column));

                 group.AddLast(item);
             }
         }
         

         void UpdateFromSettingParam(LoopGridViewSettingParam param)
         {
             if (param == null)
             {
                 return;
             }
             if (param.mItemSize != null)
             {
                 mItemSize = (Vector2)(param.mItemSize);
             }
             if (param.mItemPadding != null)
             {
                 mItemPadding = (Vector2)(param.mItemPadding);
             }
             if (param.mPadding != null)
             {
                 mPadding = (Vector4)(param.mPadding);
             }
             if (param.mGridFixedType != null)
             {
                 mGridFixedType = (GridFixedType)(param.mGridFixedType);
             }
             if (param.mFixedRowOrColumnCount != null)
             {
                 mFixedRowOrColumnCount = (int)(param.mFixedRowOrColumnCount);
             }
         }
         

         GridItemGroup GetShownGroup(int groupIndex)
         {
             if(groupIndex < 0)
             {
                 return null;
             }
             int count = mItemGroupList.Count;
             if (count == 0)
             {
                 return null;
             }
             if (groupIndex < mItemGroupList[0].GroupIndex || groupIndex > mItemGroupList[count - 1].GroupIndex)
             {
                 return null;
             }
             int i = groupIndex - mItemGroupList[0].GroupIndex;
             return mItemGroupList[i];
         }
         
         GridItemGroup GetOneItemGroupObj()
         {
             int count = mItemGroupObjPool.Count;
             if (count == 0)
             {
                 return new GridItemGroup();
             }
             GridItemGroup ret = mItemGroupObjPool[count - 1];
             mItemGroupObjPool.RemoveAt(count - 1);
             return ret;
         }
         void RecycleOneItemGroupObj(GridItemGroup obj)
         {
             mItemGroupObjPool.Add(obj);
         }


    }

}
