using System.Collections.Generic;

namespace HunDun
{
    public interface IConfigLoader
    {
        void GetAllConfigBytes(Dictionary<string, byte[]> output);
        byte[] GetOneConfigBytes(string configName);
    }
}