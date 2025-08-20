namespace HunDun
{
    public class UILoadingView:UIBaseView,IOnCreate
    {
        public static string PrefabPath => "UI/UILoading/Prefabs/UILoadingView.tscn";
        public UIProgressBar slider;

        #region override

        public void OnCreate()
        {
            this.slider = this.AddComponent<UIProgressBar>("ProgressBar");
        }
        
        #endregion
        public void SetProgress(float value)
        {
            this.slider.SetNormalizedValue(value);
        }
    }
}