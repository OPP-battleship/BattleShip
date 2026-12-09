using System;
using Avalonia.Controls;
using BattleShip.Client.Mediators;

namespace BattleShip.Client;

/// <summary>
/// Colleague: every panel knows only its mediator, never the other panels.
/// </summary>
public abstract class Panel : UserControl
{
    protected Panel(Avalonia.Controls.Panel layout)
    {
        Content = layout;
    }

    protected IPanelMediator? Mediator { get; private set; }

    public void SetMediator(IPanelMediator mediator) =>
        Mediator = mediator ?? throw new ArgumentNullException(nameof(mediator));
}
