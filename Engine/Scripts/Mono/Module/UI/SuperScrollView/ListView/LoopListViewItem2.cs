using System.Collections;
using System.Collections.Generic;
using Godot;

namespace SuperScrollView
{

    public partial class LoopListViewItem2 : Control
    {
        // indicates the item’s index in the list
        //if itemTotalCount is set -1, then the mItemIndex can be from –MaxInt to +MaxInt.
        //If itemTotalCount is set a value >=0 , then the mItemIndex can only be from 0 to itemTotalCount -1.
        int mItemIndex = -1;

        //ndicates the item’s id. 
        //This property is set when the item is created or fetched from pool, 
        //and will no longer change until the item is recycled back to pool.
        int mItemId = -1;

        LoopListView2 mParentListView = null;
        bool mIsInitHandlerCalled = false;
        string mItemPrefabName;
        float mPadding;
        float mDistanceWithViewPortSnapCenter = 0;
        int mItemCreatedCheckFrameCount = 0;
        float mStartPosOffset = 0;

        object mUserObjectData = null;
        int mUserIntData1 = 0;
        int mUserIntData2 = 0;
        string mUserStringData1 = null;
        string mUserStringData2 = null;

        public object UserObjectData
        {
            get { return mUserObjectData; }
            set { mUserObjectData = value; }
        }
        public int UserIntData1
        {
            get { return mUserIntData1; }
            set { mUserIntData1 = value; }
        }
        public int UserIntData2
        {
            get { return mUserIntData2; }
            set { mUserIntData2 = value; }
        }
        public string UserStringData1
        {
            get { return mUserStringData1; }
            set { mUserStringData1 = value; }
        }
        public string UserStringData2
        {
            get { return mUserStringData2; }
            set { mUserStringData2 = value; }
        }

        public float DistanceWithViewPortSnapCenter
        {
            get { return mDistanceWithViewPortSnapCenter; }
            set { mDistanceWithViewPortSnapCenter = value; }
        }

        public float StartPosOffset
        {
            get { return mStartPosOffset; }
            set { mStartPosOffset = value; }
        }

        public int ItemCreatedCheckFrameCount
        {
            get { return mItemCreatedCheckFrameCount; }
            set { mItemCreatedCheckFrameCount = value; }
        }

        public float Padding
        {
            get { return mPadding; }
            set { mPadding = value; }
        }
        

        public string ItemPrefabName
        {
            get
            {
                return mItemPrefabName;
            }
            set
            {
                mItemPrefabName = value;
            }
        }

        public int ItemIndex
        {
            get
            {
                return mItemIndex;
            }
            set
            {
                mItemIndex = value;
            }
        }
        public int ItemId
        {
            get
            {
                return mItemId;
            }
            set
            {
                mItemId = value;
            }
        }


        public bool IsInitHandlerCalled
        {
            get
            {
                return mIsInitHandlerCalled;
            }
            set
            {
                mIsInitHandlerCalled = value;
            }
        }

        public LoopListView2 ParentListView
        {
            get
            {
                return mParentListView;
            }
            set
            {
                mParentListView = value;
            }
        }

        public float TopY
        {
            get
            {
                ListItemArrangeType arrageType = ParentListView.ArrangeType;
                if (arrageType == ListItemArrangeType.TopToBottom)
                {
                    return Position.Y;
                }
                else if(arrageType == ListItemArrangeType.BottomToTop)
                {
                    return Position.Y - GetSize().Y;
                }
                return 0;
            }
        }

        public float BottomY
        {
            get
            {
                ListItemArrangeType arrageType = ParentListView.ArrangeType;
                if (arrageType == ListItemArrangeType.TopToBottom)
                {
                    return Position.Y + GetSize().Y;
                }
                else if (arrageType == ListItemArrangeType.BottomToTop)
                {
                    return Position.Y;
                }
                return 0;
            }
        }


        public float LeftX
        {
            get
            {
                ListItemArrangeType arrageType = ParentListView.ArrangeType;
                if (arrageType == ListItemArrangeType.LeftToRight)
                {
                    return Position.X;
                }
                else if (arrageType == ListItemArrangeType.RightToLeft)
                {
                    return Position.X - GetSize().X;
                }
                return 0;
            }
        }

        public float RightX
        {
            get
            {
                ListItemArrangeType arrageType = ParentListView.ArrangeType;
                if (arrageType == ListItemArrangeType.LeftToRight)
                {
                    return Position.X - GetSize().X;
                }
                else if (arrageType == ListItemArrangeType.RightToLeft)
                {
                    return Position.X;
                }
                return 0;
            }
        }

        public float ItemSize
        {
            get
            {
                if (ParentListView.IsVertList)
                {
                    return GetSize().Y;
                }
                else
                {
                    return GetSize().X;
                }
            }
        }

        public float ItemSizeWithPadding
        {
            get
            {
                return ItemSize + mPadding;
            }
        }
        
        
        public void GetViewCorners(Vector2[] corners)
        {
            var bottom = Position.Y + Size.Y * (1 - AnchorTop); // 下
            var top = Position.Y - Size.Y * AnchorTop; // 上
            var left = Position.X - Size.X * AnchorLeft; // 左
            var right = Position.X + Size.X * (1-AnchorLeft); // 右
            var offset = this.ParentListView.ContainerTrans.Position;
            if(this.ParentListView.IsVertList){
                bottom += this.ParentListView.ArrangeType == ListItemArrangeType.TopToBottom?offset.Y:-offset.Y;
                top += this.ParentListView.ArrangeType == ListItemArrangeType.TopToBottom?offset.Y:-offset.Y;
            }else{
                left += this.ParentListView.ArrangeType == ListItemArrangeType.LeftToRight?-offset.X:offset.X;
                right += this.ParentListView.ArrangeType == ListItemArrangeType.LeftToRight?-offset.X:offset.X;
            }
            // 左下角
            corners[0] = new Vector2(left, bottom);
            // 左上角
            corners[1] = new Vector2(left, top);
            // 右上角
            corners[2] = new Vector2(right, top);
            // 右下角
            corners[3] = new Vector2(right, bottom);
        }
    }
}
