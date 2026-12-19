namespace Examples.Common;

public interface ICreatable<out TSelf> where TSelf : ICreatable<TSelf>
{
    static abstract TSelf Create();
}

public interface ICreatable<out TSelf, in T> where TSelf : ICreatable<TSelf, T>
{
    static abstract TSelf Create(T arg);
}

public interface ICreatable<out TSelf, in T1, in T2> where TSelf : ICreatable<TSelf, T1, T2>
{
    static abstract TSelf Create(T1 arg1, T2 arg2);
}

public interface ICreatable<out TSelf, in T1, in T2, in T3> where TSelf : ICreatable<TSelf, T1, T2, T3>
{
    static abstract TSelf Create(T1 arg1, T2 arg2, T3 arg3);
}

public interface ICreatable<out TSelf, in T1, in T2, in T3, in T4> where TSelf : ICreatable<TSelf, T1, T2, T3, T4>
{
    static abstract TSelf Create(T1 arg1, T2 arg2, T3 arg3, T4 arg4);
}
