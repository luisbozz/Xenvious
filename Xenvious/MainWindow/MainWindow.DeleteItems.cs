using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Xenvious
{
    // Part of MainWindow: add, duplicate and delete of the entity pages (props, vehicles, actors, ...).
    public partial class MainWindow
    {
        /// <summary>Deletes the selected entry like the creator does, then lets the creator rebuild.</summary>
        private void DeleteEntity(EntityList.Kind kind, ComboBox list, Action after = null)
        {
            if (!m.IsProcOpen)
                return;
            int index = list.SelectedIndex;
            if (!EntityList.RemoveAt(kind, index))
                return;
            int count = EntityList.Count(kind);
            ShowEntityCount(list, count, Math.Min(index, count - 1));
            after?.Invoke();
            creatorRefresh();
        }

        /// <summary>Opens a new entry at the end and selects it. Returns its index, or -1 when the list is full.</summary>
        private int AddEntity(EntityList.Kind kind, ComboBox list)
        {
            if (!m.IsProcOpen)
                return -1;
            int index = EntityList.Add(kind);
            if (index >= 0)
                ShowEntityCount(list, index + 1, index);
            return index;
        }

        // The worker grows the list on its next pass; set it now so the new entry can be selected.
        private static void ShowEntityCount(ComboBox list, int count, int select)
        {
            if (list.Items.Count != count)
                list.ItemsSource = count > 0 ? Enumerable.Range(1, count) : null;
            list.SelectedIndex = count > 0 ? select : -1;
        }

        private void BtnPropsDelete_Click(object sender, RoutedEventArgs e) => DeleteEntity(EntityList.Kind.Prop, ddpropno);

        private void BtndpropsDelete_Click(object sender, RoutedEventArgs e) => DeleteEntity(EntityList.Kind.DynoProp, dddpropno);

        private void BtnActorDuplicate_Click(object sender, RoutedEventArgs e)
        {
            if (!m.IsProcOpen)
                return;
            int copy = EntityList.Duplicate(EntityList.Kind.Actor, ddactorno.SelectedIndex);
            if (copy < 0)
                return;
            ShowEntityCount(ddactorno, copy + 1, copy);
            creatorRefresh();
        }

        private void BtnActorDelete_Click(object sender, RoutedEventArgs e) =>
            DeleteEntity(EntityList.Kind.Actor, ddactorno, () => ActorExtraRules.Refresh());

        private void BtnVehDelete_Click(object sender, RoutedEventArgs e) =>
            DeleteEntity(EntityList.Kind.Vehicle, ddvehno, () => VehExtraRules.Refresh());

        private void BtnWeapDelete_Click(object sender, RoutedEventArgs e) => DeleteEntity(EntityList.Kind.Weapon, ddweapno);
    }
}
