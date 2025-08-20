using System;
using System.Collections;
using Godot;

namespace HunDun
{
    public class UISlider : UIBaseContainer,IOnDestroy
    {
        private Slider slider;
        private Godot.Range.ValueChangedEventHandler onValueChanged;
        private bool isWholeNumbers;
        private ArrayList valueList;

        #region override

        public void OnDestroy()
        {
            this.RemoveOnValueChanged();
        }

        #endregion
        
        void ActivatingComponent()
        {
            if (this.slider == null)
            {
                this.slider = this.GetTransform() as Slider;
                if (this.slider == null)
                {
                    Log.Error($"添加UI侧组件UISlider时，物体{this.GetTransform().Name}不是Slider组件");
                }
            }
        }
        public void SetOnValueChanged(Action<double> callback)
        {
            this.ActivatingComponent();
            this.RemoveOnValueChanged();
            this.onValueChanged = (val)=>
            {
                callback?.Invoke(val);
            };
            this.slider.ValueChanged += this.onValueChanged;
        }

        public void RemoveOnValueChanged()
        {
            if (this.onValueChanged != null)
            {
                this.slider.ValueChanged -= this.onValueChanged;
                this.onValueChanged = null;
            }
        }

        public void SetWholeNumbers(bool wholeNumbers)
        {
            this.ActivatingComponent();
            this.slider.Step = wholeNumbers ? 1 : 0;
            this.isWholeNumbers = wholeNumbers;
        }

        public void SetValueList(ArrayList valueList)
        {
            this.valueList = valueList;
            this.SetWholeNumbers(true);
            this.SetMinValue(0);
            this.SetMaxValue(valueList.Count - 1);
        }
   
        public ArrayList GetValueList()
        {
            return this.valueList;
        }
        
        public void SetWholeNumbersValue(object value)
        {
            this.ActivatingComponent();
            if (!this.isWholeNumbers)
            {
                Log.Warning("请先设置WholeNumbers为true");
                return;
            }

            for (int i = 0; i < this.valueList.Count; i++)
            {
                if (this.valueList[i] == value)
                {
                    this.slider.Value = i;
                    return;
                }
            }
        }
        
        public object GetWholeNumbersValue()
        {
            this.ActivatingComponent();
            if (!this.isWholeNumbers)
            {
                Log.Warning("请先设置WholeNumbers为true");
                return default;
            }
            var index = (int)this.slider.Value;
            return this.valueList[index];
        }
        
        /// <summary>
        /// 设置进度
        /// </summary>
        /// <param name="value">wholeNumbers 时value是ui侧的index</param>
        public void SetValue(double value)
        {
            this.ActivatingComponent();
            if (!this.isWholeNumbers)
            {
                this.slider.Value = value;
            }
            else
            {
                this.slider.Value = (int)value;
            }
        }

        /// <summary>
        /// 获取进度
        /// </summary>
        /// <returns>wholeNumbers 时value是ui侧的index</returns>
        public double GetValue()
        {
            this.ActivatingComponent();
            return this.slider.Value;
        }

        /// <summary>
        /// 设置进度
        /// </summary>
        /// <param name="value">wholeNumbers 时value是ui侧的index</param>
        public void SetNormalizedValue(double value)
        {
            this.ActivatingComponent();
            this.slider.Value = this.slider.MinValue + value * (slider.MaxValue - slider.MinValue);
        }
        
        public object GetNormalizedValue()
        {
            this.ActivatingComponent();
            return (this.slider.Value - slider.MinValue)/(this.slider.MaxValue - slider.MinValue);
        }
        
        public void SetMaxValue(double value)
        {
            this.ActivatingComponent();
            this.slider.MaxValue = value;
        }

        public void SetMinValue(double value)
        {
            this.ActivatingComponent();
            this.slider.MinValue = value;
        }
    }
}
