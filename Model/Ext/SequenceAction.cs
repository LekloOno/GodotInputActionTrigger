using System.Collections.Generic;
using GIAT.Interface;

namespace GIAT.Model.Ext;

public abstract class HierarchyAction<T> : IAction<T>
{
    protected List<IAction<T>> _actions;
    public bool Do(T signal)
    {
        foreach (IAction<T> action in _actions)
            if (action.Do(signal))
                return true;

        return false;
    }
}