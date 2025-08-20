using Godot;

namespace HunDun
{
    public partial class I18NText : Label
    {
        private string key;

        private bool enable = false;
        public void SetEnable(bool val)
        {
            if(enable == val) return;
            if (enable)
            {
                I18NBridge.Instance.OnLanguageChangeEvt += OnSwitchLanguage;
            }
            else
            {
                I18NBridge.Instance.OnLanguageChangeEvt -= OnSwitchLanguage;
            }
        }
        public override void _EnterTree()
        {
            base._EnterTree();
            key = GetMeta("Key").As<string>();
            OnSwitchLanguage();
            SetEnable(true);
        }

        public override void _ExitTree()
        {
            base._ExitTree();
            SetEnable(false);
        }

        private void OnSwitchLanguage()
        {
            Text = I18NBridge.Instance.GetText(key);
        }
    }


}