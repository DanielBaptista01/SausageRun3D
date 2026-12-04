// Sausage Run 3D / Scooby - compatibilidade de chaves TEMPORARIAS em memoria.
// Unity 6.6: GetInstanceID() foi removido (CS0619).
// Nao converta EntityId para int via GetHashCode(): isso pode gerar colisoes.
// Este adaptador atribui inteiros distintos a EntityIds durante a sessao.
// ATENCAO: nao serializar/persistir estes numeros; para migracao permanente
// atualizar os consumidores e colecoes para UnityEngine.EntityId.
using System;
using System.Collections.Generic;

namespace UnityEngine
{
    public static class ScoobyUnity66ObjectKeyCompat
    {
        private static readonly Dictionary<EntityId, int> SessionKeys = new Dictionary<EntityId, int>();
        private static int nextKey;

        public static int GetScoobyRuntimeKey66(this Object target)
        {
            if (target == null) return 0;
            EntityId entityId = target.GetEntityId();

            lock (SessionKeys)
            {
                if (SessionKeys.TryGetValue(entityId, out int existing))
                    return existing;

                if (nextKey == int.MaxValue)
                    throw new InvalidOperationException("Limite de chaves temporarias do Scooby excedido.");

                int assigned = ++nextKey;
                SessionKeys.Add(entityId, assigned);
                return assigned;
            }
        }
    }
}
