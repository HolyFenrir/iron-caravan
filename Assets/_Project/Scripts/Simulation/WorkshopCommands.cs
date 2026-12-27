namespace IronCaravan.Simulation
{
    public sealed class BuyWagonCommand : IEditorCommand
    {
        private readonly CaravanGame _game;
        private readonly WagonSpec _spec;
        private readonly int _index;
        private Wagon _wagon;

        public BuyWagonCommand(CaravanGame game, WagonSpec spec, int index)
        { _game = game; _spec = spec; _index = index; }

        public string Label => _spec.Name + " satın al";

        public bool Execute()
        {
            if (!_game.Wallet.TrySpend(_spec.Price)) return false;
            if (_wagon == null) _wagon = _game.CreateWagon(_spec);
            _game.Train.InsertWagon(_index, _wagon);
            return true;
        }

        public void Undo()
        {
            _game.Train.RemoveWagon(_wagon);
            _game.Wallet.Add(_spec.Price);
        }
    }

    public sealed class BuyPartCommand : IEditorCommand
    {
        private readonly CaravanGame _game;
        private readonly int _part;
        private int _paid;

        public BuyPartCommand(CaravanGame game, int part) { _game = game; _part = part; }

        public string Label => _game.Content.Parts[_part].Name + " yükselt";

        public bool Execute()
        {
            if (_game.PartLevel(_part) >= _game.Content.Parts[_part].MaxLevel) return false;
            int cost = _game.PartCost(_part);
            if (!_game.Wallet.TrySpend(cost)) return false;
            _paid = cost;
            _game.SetPartLevel(_part, _game.PartLevel(_part) + 1);
            return true;
        }

        public void Undo()
        {
            _game.SetPartLevel(_part, _game.PartLevel(_part) - 1);
            _game.Wallet.Add(_paid);
        }
    }

    public sealed class SellWagonCommand : IEditorCommand
    {
        private readonly CaravanGame _game;
        private readonly Wagon _wagon;
        private int _index;
        private int _refund;

        public SellWagonCommand(CaravanGame game, Wagon wagon) { _game = game; _wagon = wagon; }

        public string Label => _wagon.Spec.Name + " sat";

        public bool Execute()
        {
            if (!_wagon.IsEmpty) return false;
            _index = _game.Train.IndexOf(_wagon) - 1;
            if (_index < 0 || !_game.Train.RemoveWagon(_wagon)) return false;
            _refund = (int)(_wagon.Spec.Price * _game.Rules.WagonResaleFactor);
            _game.Wallet.Add(_refund);
            return true;
        }

        public void Undo()
        {
            _game.Wallet.Spend(_refund);
            _game.Train.InsertWagon(_index, _wagon);
        }
    }

    public sealed class AutoArrangeCommand : IEditorCommand
    {
        private readonly CaravanGame _game;
        private Wagon[] _before;
        private int _count;

        public AutoArrangeCommand(CaravanGame game) { _game = game; }

        public string Label => "Otomatik diz";

        public bool Execute()
        {
            var train = _game.Train;
            if (train.WagonCount < 2) return false;
            _count = train.WagonCount;
            if (_before == null || _before.Length < _count) _before = new Wagon[_count];
            int i = 0;
            for (var n = train.Chain.Head.Next; n != null; n = n.Next) _before[i++] = n.Value;
            train.AutoArrange(ShuntingComparer.Instance);
            return true;
        }

        public void Undo() => _game.Train.RestoreOrder(_before, _count);
    }

    public sealed class TurnaroundCommand : IEditorCommand
    {
        private readonly CaravanGame _game;
        public TurnaroundCommand(CaravanGame game) { _game = game; }
        public string Label => "Döner tabla";

        public bool Execute()
        {
            if (_game.Train.WagonCount < 2) return false;
            _game.Train.TurnAroundWagons();
            return true;
        }

        public void Undo() => _game.Train.TurnAroundWagons();
    }
}
