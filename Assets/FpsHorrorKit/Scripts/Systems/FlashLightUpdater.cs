namespace FpsHorrorKit
{
    using UnityEngine;
    using UnityEngine.UI;

    public class FlashLightUpdater : MonoBehaviour
    {
        [SerializeField] private Item itemFlashLight;
        [SerializeField] private Image flashLightBatteryImage;
        [SerializeField] private float batteryDecraseSpeed = 0f; // 设为 0，不再随时间减少


        private void Start()
        {
            if (itemFlashLight != null)
            {
                if (itemFlashLight.energyLevel <= 0)
                {
                    itemFlashLight.energyLevel = 100f; // 初始不满时可选设为满值
                }
                itemFlashLight.isEnergyEnough = true;
            }
            if (flashLightBatteryImage != null && itemFlashLight != null)
            {
                flashLightBatteryImage.fillAmount = itemFlashLight.energyLevel / 100f;
            }
        }

        public void UpdateBattery(float energyLevel)
        {
            itemFlashLight.energyLevel += energyLevel;
            if (itemFlashLight.energyLevel > 100)
            {
                itemFlashLight.energyLevel = 100;
            }
            if (flashLightBatteryImage != null)
            {
                flashLightBatteryImage.fillAmount = itemFlashLight.energyLevel / 100f;
            }
        }

        private void LateUpdate()
        {
            if (itemFlashLight != null)
            {
                if (itemFlashLight.isUsingItem)
                {
                    // 注释掉下面这行，能量就不会慢慢减少了
                    // itemFlashLight.energyLevel -= Time.deltaTime * batteryDecraseSpeed;

                    if (itemFlashLight.energyLevel > 0)
                    {
                        if (flashLightBatteryImage != null)
                        {
                            flashLightBatteryImage.fillAmount = itemFlashLight.energyLevel / 100f;
                        }

                        itemFlashLight.isEnergyEnough = true;
                        ItemUsageSystem.Instance._light.SetActive(true);
                    }
                    else
                    {
                        itemFlashLight.isEnergyEnough = false;
                        ItemUsageSystem.Instance._light.SetActive(false);
                    }
                }
            }
        }
    }
}
