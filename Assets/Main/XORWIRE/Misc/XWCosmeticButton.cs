using UnityEngine;

using Xorwire.Network;
using Xorwire.Cosmetics;
using Xorwire.Properties;

public class XWCosmeticButton : MonoBehaviour
{
    [SerializeField] private TagReference tagToCheck;
    [SerializeField] private NetCosmetic cosmetic;

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag(tagToCheck))
            XorwireNetwork.SetCosmetic(cosmetic);
    }
}
