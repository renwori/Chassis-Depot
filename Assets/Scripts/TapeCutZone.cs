using UnityEngine;

namespace PostOffice.Controls
{
    /// <summary>
    /// триггер над скотчем коробки. создаётся автоматически компонентом TapedBox -
    /// вручную вешать не нужно.
    /// </summary>
    [AddComponentMenu("")]
    public class TapeCutZone : MonoBehaviour
    {
        public TapedBox box;
    }
}
