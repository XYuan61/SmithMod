using TaleWorlds.Library;

namespace SmithMod.GUI.Mixins
{
    /// <summary>
    /// 装备属性展示项（键值对）
    /// </summary>
    internal class EquipmentStatVM : ViewModel
    {
        private string _name;
        private string _value;

        [DataSourceProperty]
        public string Name
        {
            get => _name;
            set
            {
                if (_name != value)
                {
                    _name = value;
                    OnPropertyChanged(nameof(Name));
                }
            }
        }

        [DataSourceProperty]
        public string Value
        {
            get => _value;
            set
            {
                if (_value != value)
                {
                    _value = value;
                    OnPropertyChanged(nameof(Value));
                }
            }
        }

        public EquipmentStatVM(string name, string value)
        {
            _name = name;
            _value = value;
        }
    }
}
