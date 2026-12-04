namespace AddressableResources
{
    internal enum InstanceState
    {
        Reserved,
        Borrowed,
        Pooled,
        Destroying,
        Dead
    }
}
