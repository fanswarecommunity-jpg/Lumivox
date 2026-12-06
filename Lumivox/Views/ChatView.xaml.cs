using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Lumivox.Helpers;
using Lumivox.ViewModels;

namespace Lumivox.Views;

public partial class ChatView : UserControl
{
    public ChatView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is ChatViewModel oldVm)
            oldVm.Messages.CollectionChanged -= Messages_CollectionChanged;
        if (e.NewValue is ChatViewModel newVm)
            newVm.Messages.CollectionChanged += Messages_CollectionChanged;
    }

    private void Messages_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add)
            Dispatcher.BeginInvoke(MessagesScroll.ScrollToEnd);
    }

    private void MessageInput_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is ChatViewModel vm)
        {
            if (vm.SendMessageCommand.CanExecute(null))
                vm.SendMessageCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void MessageRow_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement el)
            AnimationHelper.FadeIn(el, 0, 0, 10);
    }

    private async void ReactionChip_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string emoji && DataContext is ChatViewModel vm)
        {
            AnimationHelper.ScalePop(btn);
            // Walk up to find MessageItemViewModel
            FrameworkElement? cur = btn;
            while (cur is not null && cur.DataContext is not MessageItemViewModel)
                cur = System.Windows.Media.VisualTreeHelper.GetParent(cur) as FrameworkElement;

            if (cur?.DataContext is MessageItemViewModel item)
                await vm.ToggleReactionOnItemAsync(item, emoji);
        }
    }

    private async void QuickReact_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string emoji &&
            btn.DataContext is MessageItemViewModel item &&
            DataContext is ChatViewModel vm)
        {
            await vm.ToggleReactionOnItemAsync(item, emoji);
        }
    }
}
