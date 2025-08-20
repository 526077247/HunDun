using System;
using System.Collections;
using Godot;

namespace HunDun
{
    public class UIProgressBar : UIBaseContainer
    {
        private ProgressBar slider;
        
        void ActivatingComponent()
        {
            if (this.slider == null)
            {
                this.slider = this.GetTransform() as ProgressBar;
                if (this.slider == null)
                {
                    Log.Error($"添加UI侧组件UIProgressBar时，物体{this.GetTransform().Name}不是ProgressBar组件");
                }
            }
        }
        
        
        /// <summary>
        /// 设置进度
        /// </summary>
        /// <param name="value">wholeNumbers 时value是ui侧的index</param>
        public void SetValue(double value)
        {
            this.ActivatingComponent();
            this.slider.Value = value;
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
