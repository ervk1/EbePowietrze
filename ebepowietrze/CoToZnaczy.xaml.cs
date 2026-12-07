using EbePowietrze.ViewModels;

namespace EbePowietrze;

public partial class CoToZnaczyPage : ContentPage
{
    public CoToZnaczyPage(MainViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}