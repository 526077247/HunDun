using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Godot;

namespace HunDun
{
    public class UIText : UIBaseContainer,II18N
    {
        private Label text;
        private I18NText i18nCompTouched;
        private I18NKey textKey;
        private object[] keyParams;
        
        void ActivatingComponent()
        {
            if (this.text == null)
            {
                this.text = this.GetTransform() as Label;
                if (this.text == null)
                {
                    Log.Info($"添加UI侧组件UIText时，物体{this.GetTransform().Name}不是Text组件");
                }
                
                this.i18nCompTouched = this.GetTransform() as I18NText;
            }
        }
        
        public void OnLanguageChange()
        {
            this.ActivatingComponent();
            if (this.textKey != default)
            {
                if (I18NManager.Instance.I18NTryGetText(this.textKey, out var text) && this.keyParams != null)
                    text = string.Format(text, this.keyParams);
                this.text.Text = text;
            }
        }

        /// <summary>
        /// 当手动修改text的时候，需要将mono的i18textcomponent给禁用掉
        /// </summary>
        /// <param name="enable"></param>
        void DisableI18Component(bool enable = false)
        {
            this.ActivatingComponent();
            if (this.i18nCompTouched != null)
            {
                this.i18nCompTouched.SetEnable(enable);
                if (!enable)
                    Log.Warning($"组件{this.GetTransform().Name}, text在逻辑层进行了修改，所以应该去掉去预设里面的I18N组件，否则会被覆盖");
            }
        }

        public string GetText()
        {
            this.ActivatingComponent();
            return this.text.Text;
        }

        public void SetText(string text)
        {
            this.DisableI18Component();
            this.textKey = default;
            this.text.Text = text;
        }
        public void SetI18NKey(I18NKey key)
        {
            if (key == default)
            {
                this.SetText("");
                return;
            }
            this.DisableI18Component();
            this.textKey = key;
            this.SetI18NText(null);
        }
        public void SetI18NKey(I18NKey key, params object[] paras)
        {
            if (key == default)
            {
                this.SetText("");
                return;
            }
            this.DisableI18Component();
            this.textKey = key;
            this.SetI18NText(paras);
        }

        public void SetI18NText(params object[] paras)
        {
            if (this.textKey == default)
            {
                Log.Error("there is not key ");
            }
            else
            {
                this.DisableI18Component();
                this.keyParams = paras;
                if (I18NManager.Instance.I18NTryGetText(this.textKey, out var text) && paras != null)
                    text = string.Format(text, paras);
                this.text.Text = text;
            }
        }

        public void SetTextColor(Color color)
        {
            this.ActivatingComponent();
            this.text.Modulate = color;
        }

        public void SetTextWithColor(string text, string colorstr)
        {
            if (string.IsNullOrEmpty(colorstr))
                this.SetText(text);
            else
                this.SetText($"<color={colorstr}>{text}</color>");
        }
    }
}
