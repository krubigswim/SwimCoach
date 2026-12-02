namespace SwimCoach;

public class AppShell : Shell
{
	public AppShell()
	{
		FlyoutBehavior = FlyoutBehavior.Disabled;
		Title = "SwimCoach";

		Items.Add(new ShellContent
		{
			Title = "Home",
			ContentTemplate = new DataTemplate(() => new MainPage()),
			Route = "MainPage"
		});
	}
}