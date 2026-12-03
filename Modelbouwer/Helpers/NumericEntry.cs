using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace Modelbouwer.Helpers;

/// <summary>
/// Entry of an amount in a formatted TextBox (KAN-303).
/// <list type="bullet">
/// <item>Entering the box selects the whole text, so the typed amount replaces it.</item>
/// <item>While typing, the text stays as typed ("2", "2,5"): the amount goes to the source after every key, so the
/// save button and the "not saved" message follow, but the format is not put back into the box. Without this the
/// box shows "2,00" after the first key and the next keys give "2,99,00".</item>
/// <item>Leaving the box shows the amount in the binding's format ("2,00", "2,50").</item>
/// </list>
/// Use it with <c>UpdateSourceTrigger=LostFocus</c>; this behavior updates the source itself while typing.
/// </summary>
public static class NumericEntry
{
	public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
		"IsEnabled", typeof( bool ), typeof( NumericEntry ), new PropertyMetadata( false, OnIsEnabledChanged ) );

	public static bool GetIsEnabled( DependencyObject element ) => (bool)element.GetValue( IsEnabledProperty );

	public static void SetIsEnabled( DependencyObject element, bool value ) => element.SetValue( IsEnabledProperty, value );

	/// <summary>The text as the user typed it last, to put back when the source writes its formatted value.</summary>
	private static readonly DependencyProperty TypedTextProperty = DependencyProperty.RegisterAttached(
		"TypedText", typeof( string ), typeof( NumericEntry ), new PropertyMetadata( null ) );

	/// <summary>Set while the text changes by the source or by this behavior, so that change is not handled as typing.</summary>
	private static readonly DependencyProperty IsBusyProperty = DependencyProperty.RegisterAttached(
		"IsBusy", typeof( bool ), typeof( NumericEntry ), new PropertyMetadata( false ) );

	private static void OnIsEnabledChanged( DependencyObject d, DependencyPropertyChangedEventArgs e )
	{
		if ( d is not TextBox textBox )
			return;

		textBox.GotKeyboardFocus -= OnGotKeyboardFocus;
		textBox.PreviewMouseLeftButtonDown -= OnPreviewMouseLeftButtonDown;
		textBox.LostKeyboardFocus -= OnLostKeyboardFocus;
		textBox.TextChanged -= OnTextChanged;

		if ( e.NewValue is true )
		{
			textBox.GotKeyboardFocus += OnGotKeyboardFocus;
			textBox.PreviewMouseLeftButtonDown += OnPreviewMouseLeftButtonDown;
			textBox.LostKeyboardFocus += OnLostKeyboardFocus;
			textBox.TextChanged += OnTextChanged;
		}
	}

	private static void OnGotKeyboardFocus( object sender, KeyboardFocusChangedEventArgs e ) => ( (TextBox)sender ).SelectAll();

	/// <summary>A click into a box without focus selects all instead of placing the caret.</summary>
	private static void OnPreviewMouseLeftButtonDown( object sender, MouseButtonEventArgs e )
	{
		var textBox = (TextBox)sender;
		if ( textBox.IsKeyboardFocusWithin )
			return;

		e.Handled = true;
		textBox.Focus();
	}

	/// <summary>Sends the typed amount to the source and keeps the typed text and caret in the box.</summary>
	private static void OnTextChanged( object sender, TextChangedEventArgs e )
	{
		var textBox = (TextBox)sender;
		if ( (bool)textBox.GetValue( IsBusyProperty ) || !textBox.IsKeyboardFocusWithin )
			return;

		var typed = textBox.Text;
		var caret = textBox.CaretIndex;
		textBox.SetValue( TypedTextProperty, typed );

		RunBusy( textBox, () =>
		{
			textBox.GetBindingExpression( TextBox.TextProperty )?.UpdateSource();
			Restore( textBox, typed, caret );
		} );

		// The source can also answer after this handler (a value rounded and set again); put the typed text back then.
		_ = textBox.Dispatcher.BeginInvoke( () =>
		{
			if ( textBox.IsKeyboardFocusWithin && Equals( textBox.GetValue( TypedTextProperty ), typed ) )
				RunBusy( textBox, () => Restore( textBox, typed, caret ) );
		}, DispatcherPriority.Input );
	}

	private static void RunBusy( TextBox textBox, Action action )
	{
		textBox.SetValue( IsBusyProperty, true );
		try
		{
			action();
		}
		finally
		{
			textBox.SetValue( IsBusyProperty, false );
		}
	}

	private static void Restore( TextBox textBox, string typed, int caret )
	{
		if ( textBox.Text == typed )
			return;

		textBox.Text = typed;
		textBox.CaretIndex = Math.Min( caret, typed.Length );
	}

	/// <summary>Shows the stored amount formatted (for example 3 becomes 3,00 and 2,5 becomes 2,50).</summary>
	private static void OnLostKeyboardFocus( object sender, KeyboardFocusChangedEventArgs e )
	{
		var textBox = (TextBox)sender;
		textBox.SetValue( TypedTextProperty, null );

		var binding = textBox.GetBindingExpression( TextBox.TextProperty );
		if ( binding == null )
			return;

		RunBusy( textBox, () =>
		{
			binding.UpdateSource();
			if ( !binding.HasValidationError )
				binding.UpdateTarget();
		} );
	}
}
