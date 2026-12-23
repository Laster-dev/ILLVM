#nullable enable

using System.Collections.Generic;

namespace System.Collections
{
    public static class StructuralComparisons
    {
        private static IComparer? s_structuralComparer;
        private static IEqualityComparer? s_structuralEqualityComparer;

        public static IComparer StructuralComparer =>
            s_structuralComparer ??= new StructuralComparerImpl();

        public static IEqualityComparer StructuralEqualityComparer =>
            s_structuralEqualityComparer ??= new StructuralEqualityComparerImpl();

        private sealed class StructuralComparerImpl : IComparer
        {
            public int Compare(object? x, object? y)
            {
                if (x is null)
                {
                    return y is null ? 0 : -1;
                }

                if (y is null)
                {
                    return 1;
                }

                if (x is IStructuralComparable sc)
                {
                    return sc.CompareTo(y, this);
                }

                if (x is IList xList && y is IList yList)
                {
                    int minLen = xList.Count < yList.Count ? xList.Count : yList.Count;
                    for (int i = 0; i < minLen; i++)
                    {
                        int cmp = Compare(xList[i], yList[i]);
                        if (cmp != 0)
                        {
                            return cmp;
                        }
                    }

                    return xList.Count.CompareTo(yList.Count);
                }

                return Comparer<object>.Default.Compare(x, y);
            }
        }

        private sealed class StructuralEqualityComparerImpl : IEqualityComparer
        {
            public new bool Equals(object? x, object? y)
            {
                if (x is null)
                {
                    return y is null;
                }

                if (y is null)
                {
                    return false;
                }

                if (ReferenceEquals(x, y))
                {
                    return true;
                }

                if (x is IStructuralEquatable se)
                {
                    return se.Equals(y, this);
                }

                if (x is IList xList && y is IList yList)
                {
                    if (xList.Count != yList.Count)
                    {
                        return false;
                    }

                    for (int i = 0; i < xList.Count; i++)
                    {
                        if (!Equals(xList[i], yList[i]))
                        {
                            return false;
                        }
                    }

                    return true;
                }

                return EqualityComparer<object>.Default.Equals(x, y);
            }

            public int GetHashCode(object? obj)
            {
                if (obj is null)
                {
                    return 0;
                }

                if (obj is IStructuralEquatable se)
                {
                    return se.GetHashCode(this);
                }

                if (obj is IList list)
                {
                    int hash = 17;
                    for (int i = 0; i < list.Count; i++)
                    {
                        hash = hash * 31 + GetHashCode(list[i]);
                    }

                    return hash;
                }

                return EqualityComparer<object>.Default.GetHashCode(obj);
            }
        }
    }
}
