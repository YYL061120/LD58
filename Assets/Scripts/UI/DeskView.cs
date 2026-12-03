using TMPro;
using UnityEngine;

namespace DebtJam.UI
{
    /// <summary>The cubicle: computer, phone book (desk phone) and address book (car keys).</summary>
    public class DeskView : MonoBehaviour
    {
        Hotspot computer, phone, keys;

        public void Build(GameUIRoot ui, GameFlow flow)
        {
            var a = ui.art;
            UIKit.FullImg(transform, "Desk", a.desk, Color.white);
            var hComputer = Hover(a.deskComputerHover, "Computer: messages and debtor files");
            var hPhone = Hover(a.deskPhoneHover, "Phone: call a debtor");
            var hKeys = Hover(a.deskKeysHover, "Car keys: address book and home visits");

            computer = UIKit.Hotspot(transform, "Hot_Computer", 325, 225, 785, 600, hComputer, flow.OpenComputer);
            phone = UIKit.Hotspot(transform, "Hot_Phone", 0, 770, 373, 300, hPhone, flow.OpenPhoneBook);
            keys = UIKit.Hotspot(transform, "Hot_Keys", 1135, 345, 140, 190, hKeys, flow.OpenAddressBook);
        }

        GameObject Hover(Sprite s, string hint)
        {
            var img = UIKit.FullImg(transform, "Hover", s, s ? Color.white : new Color(1, 1, 1, 0));
            var bar = UIKit.Img(img.transform, "HintBar", null, 370, 1010, 700, 52, new Color(0, 0, 0, 0.7f));
            UIKit.Text(bar.transform, "Hint", hint, 0, 0, 700, 52, 34, Color.white, TextAlignmentOptions.Center);
            return img.gameObject;
        }

        public void SetInteractable(bool on) => computer.interactable = phone.interactable = keys.interactable = on;
    }
}
