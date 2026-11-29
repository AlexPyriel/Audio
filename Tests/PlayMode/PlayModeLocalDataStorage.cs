using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using GDF.LocalDataStorage;

namespace GDF.Audio.Tests.PlayMode
{
    /// <summary>Volatile <see cref="ILocalDataStorage"/> for play mode tests: nothing touches disk or PlayerPrefs.</summary>
    internal sealed class PlayModeLocalDataStorage : ILocalDataStorage
    {
        private readonly Dictionary<(Type, string), LocalData> _store = new();

        public event Action<Type> DataSaved;
        public event Action<Type> DataDeleted;
        public event Action AllDeleted;

        public void Save<TData>(TData data) where TData : LocalData => Save(string.Empty, data);

        public void Save<TData>(string slot, TData data) where TData : LocalData
        {
            _store[(typeof(TData), slot ?? string.Empty)] = data;
            DataSaved?.Invoke(typeof(TData));
        }

        public bool TryLoad<TData>(out TData data) where TData : LocalData => TryLoad(string.Empty, out data);

        public bool TryLoad<TData>(string slot, out TData data) where TData : LocalData
        {
            data = _store.TryGetValue((typeof(TData), slot ?? string.Empty), out LocalData stored) ? stored as TData : null;
            return data != null;
        }

        public ELocalDataStatus GetStatus<TData>(string slot = "") where TData : LocalData =>
            _store.ContainsKey((typeof(TData), slot ?? string.Empty)) ? ELocalDataStatus.Available : ELocalDataStatus.Missing;

        public void Delete<TData>() where TData : LocalData => Delete<TData>(string.Empty);

        public void Delete<TData>(string slot) where TData : LocalData
        {
            _store.Remove((typeof(TData), slot ?? string.Empty));
            DataDeleted?.Invoke(typeof(TData));
        }

        public IEnumerable<string> ListSlots<TData>() where TData : LocalData
        {
            foreach ((Type type, string slot) in _store.Keys)
            {
                if (type == typeof(TData))
                    yield return slot;
            }
        }

        public void DeleteAll()
        {
            _store.Clear();
            AllDeleted?.Invoke();
        }

        public UniTask SaveAsync<TData>(TData data, CancellationToken cancellationToken = default) where TData : LocalData
        {
            Save(data);
            return UniTask.CompletedTask;
        }

        public UniTask SaveAsync<TData>(string slot, TData data, CancellationToken cancellationToken = default) where TData : LocalData
        {
            Save(slot, data);
            return UniTask.CompletedTask;
        }

        public UniTask<(bool Found, TData Data)> TryLoadAsync<TData>(CancellationToken cancellationToken = default) where TData : LocalData =>
            UniTask.FromResult((TryLoad(out TData data), data));

        public UniTask<(bool Found, TData Data)> TryLoadAsync<TData>(string slot, CancellationToken cancellationToken = default) where TData : LocalData =>
            UniTask.FromResult((TryLoad(slot, out TData data), data));

        public UniTask DeleteAsync<TData>(string slot = "", CancellationToken cancellationToken = default) where TData : LocalData
        {
            Delete<TData>(slot);
            return UniTask.CompletedTask;
        }

        public UniTask DeleteAllAsync(CancellationToken cancellationToken = default)
        {
            DeleteAll();
            return UniTask.CompletedTask;
        }
    }
}
