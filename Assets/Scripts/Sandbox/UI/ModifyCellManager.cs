using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Glitchers.EcoKnow.Sandbox.Grid;
using UnityEngine;

namespace Glitchers.EcoKnow.Sandbox.UI
{
    public enum ModifyMode { NONE, INTRODUCE, HARVEST };
    public enum TileSelectMode
    {
        SELECTED = 0,
        SELECT_ALL = 1,
        ABUNDANT = 2,
        VULNERABLE = 3,
        DESELECT_ALL = 4
    }

    public class ModifyCellManager : MonoBehaviour
    {
        [SerializeField] private ModifyCellModal _modifyCellModal;
        private SandboxUI _sandboxUI => this.GetComponentInParent<SandboxUI>();
        private int SelectedEntityIndex => _sandboxUI != null ? _sandboxUI.SelectedEntityIndex : 0; //The parent UI should be the authority here


        private ModifyMode _modifyMode = ModifyMode.NONE;
        public ModifyMode CurrentMode => _modifyMode;
        public bool IsModifying => _modifyMode != ModifyMode.NONE;


        public Action<ModifyMode> onEnterModifyMode;
        public Action onModifySuccess;
        public Action onExitModifyMode;

        private List<Cell> _selectedCells = new List<Cell>();

        private const string LogChannel = "[ModifyCellManager]";

        public void Init()
        {
            ExitModifyMode();

            if (SandboxManager.Instance.GridManager != null)
            {
                SandboxManager.Instance.GridManager.OnCellClicked += OnCellClicked;
            }
        }

        public void Cleanup()
        {
            ExitModifyMode();

            onEnterModifyMode = null;
            onModifySuccess = null;
            onExitModifyMode = null;

            if (SandboxManager.Instance.GridManager != null)
            {
                SandboxManager.Instance.GridManager.OnCellClicked -= OnCellClicked;
            }
        }

        #region Callbacks
        public void OnHarvestSelected()
        {
            if ((SandboxManager.CanPerformAction() && SelectedEntityIndex >= 0))
            {
                EnterModifyMode(ModifyMode.HARVEST);
            }
            else
            {
                Debug.LogError($"{LogChannel} Cannot select action, no action points remaining!");
            }
        }

        public void OnIntroduceSelected()
        {
            if ((SandboxManager.CanPerformAction() && SelectedEntityIndex >= 0))
            {
                EnterModifyMode(ModifyMode.INTRODUCE);
            }
            else
            {
                Debug.LogError($"{LogChannel} Cannot select action, no action points remaining!");
            }
        }

        public void OnTileSelectOptionChanged(int change)
        {
            Debug.Log(change);

            if (IsModifying)
            {
                if (change == (int)TileSelectMode.SELECTED)
                {
                    //do nothing
                }
                else if (change == (int)TileSelectMode.SELECT_ALL)
                {
                    SelectAllCells();
                }
                else if (change == (int)TileSelectMode.ABUNDANT)
                {
                    SelectAllCellsInState(CellEntity.State.ABUNDANT);
                }
                else if (change == (int)TileSelectMode.VULNERABLE)
                {
                    SelectAllCellsInState(CellEntity.State.VULNERABLE);
                }
                else if (change == (int)TileSelectMode.DESELECT_ALL)
                {
                    ClearSelectedCells();
                }

                _modifyCellModal?.UpdateModal(SelectedEntityIndex, _selectedCells);
            }
        }

        public void OnInputModified()
        {
            _modifyCellModal?.UpdateModal(SelectedEntityIndex, _selectedCells);
        }

        public void OnCellClicked(Cell cell)
        {
            if (IsModifying)
            {
                if (_selectedCells.Contains(cell))
                {
                    _selectedCells.Remove(cell);
                    cell.ShowSelected(false);
                }
                else
                {
                    _selectedCells.Add(cell);
                    cell.ShowSelected(true);
                }

                _modifyCellModal?.UpdateModal(SelectedEntityIndex, _selectedCells);
            }
        }

        public void SelectAllCells()
        {
            GridManager gridManager = SandboxManager.Instance.GridManager;
            if (gridManager != null)
            {
                Vector2 gridSize = gridManager.GridSize;
                for (int row = 0; row < gridSize.y; row++)
                {
                    for (int column = 0; column < gridSize.x; column++)
                    {
                        Cell cell = gridManager.FindCellAtPosition(column, row);
                        if ((cell != null) && (!_selectedCells.Contains(cell)))
                        {
                            _selectedCells.Add(cell);
                            cell.ShowSelected(true);
                        }
                    }
                }
            }
        }

        public void SelectAllCellsInState(CellEntity.State state)
        {
            ClearSelectedCells();

            GridManager gridManager = SandboxManager.Instance.GridManager;
            EntityManager entityManager = SandboxManager.Instance.EntityManager;
            if ((gridManager != null) && (entityManager != null))
            {
                Vector2 gridSize = gridManager.GridSize;
                for (int row = 0; row < gridSize.y; row++)
                {
                    for (int column = 0; column < gridSize.x; column++)
                    {
                        CellEntity cellEntity = entityManager.GetEntitiesForCell(column, row).FirstOrDefault(x => x.Index == SelectedEntityIndex);
                        if ((cellEntity != null) && (cellEntity.CurrentState == state))
                        {
                            Cell cell = gridManager.FindCellAtPosition(column, row);
                            if ((cell != null) && (!_selectedCells.Contains(cell)))
                            {
                                _selectedCells.Add(cell);
                                cell.ShowSelected(true);
                            }
                        }
                    }
                }
            }
        }

        public void ClearSelectedCells()
        {
            if (_selectedCells == null)
            {
                return;
            }

            foreach (Cell cell in _selectedCells)
            {
                cell.ShowSelected(false);
            }

            _selectedCells.Clear();
        }
        #endregion

        private void EnterModifyMode(ModifyMode mode)
        {
            _modifyMode = mode;
            ClearSelectedCells();

            if (_modifyMode != ModifyMode.NONE)
            {
                ShowModal(SelectedEntityIndex, _modifyMode);
            }

            onEnterModifyMode?.Invoke(_modifyMode);
        }

        public void ExitModifyMode()
        {
            _modifyMode = ModifyMode.NONE;
            _modifyCellModal?.HideModal();
            ClearSelectedCells();

            onExitModifyMode?.Invoke();
        }

        #region Events
        private void OnModifySuccess(ModifyMode modifyMode)
        {
            ExitModifyMode();

            Data.EventType eventType;
            if (modifyMode == ModifyMode.HARVEST)
            {
                eventType = Data.EventType.HARVEST;
            }
            else if (modifyMode == ModifyMode.INTRODUCE)
            {
                eventType = Data.EventType.INTRODUCE;
            }
            else
            {
                //Only harvest and introduce count as actions, so no action is completed for any other mode
                Debug.LogWarning($"{LogChannel} Modify success reported for unsupported mode {modifyMode}, no action completed");
                return;
            }

            SandboxManager.CompleteAction(eventType);
            onModifySuccess?.Invoke();
        }

        private void OnModifyCancelled()
        {
            ExitModifyMode();
        }
        #endregion

        public void ShowModal(int entityIndex, ModifyMode modifyMode)
        {
            if (modifyMode == ModifyMode.INTRODUCE)
            {
                StartCoroutine(ShowIntroduceModal(entityIndex));
            }
            else if (modifyMode == ModifyMode.HARVEST)
            {
                StartCoroutine(ShowHarvestModal(entityIndex));
            }
        }

        #region Harvest
        private IEnumerator ShowHarvestModal(int entityIndex)
        {
            _modifyCellModal?.ShowModal(ModifyMode.HARVEST, entityIndex, OnInputModified, OnHarvestConfirmed, OnModifyCancelled);
            yield return new WaitForEndOfFrame();
            _modifyCellModal?.UpdateModal(entityIndex, _selectedCells);
        }

        protected void OnHarvestConfirmed(ModifyCellModal.UnitMode unitMode, float amount)
        {
            _modifyCellModal?.HideModal();

            int successCount = 0;
            EntityManager entityManager = SandboxManager.Instance.EntityManager;
            if ((entityManager != null) && (_selectedCells.Count > 0))
            {
                //Work out what each cell would actually lose before applying anything
                int[] requestedAmounts = new int[_selectedCells.Count];
                int totalToChange = 0;
                for (int i = 0; i < _selectedCells.Count; i++)
                {
                    Cell cell = _selectedCells[i];
                    int cellPopulation = entityManager.GetPopulationInCell(cell.Column, cell.Row, SelectedEntityIndex);
                    requestedAmounts[i] = ModifyCellModal.GetRequestedAmount(unitMode, amount, cellPopulation);
                    totalToChange += Mathf.Min(requestedAmounts[i], Mathf.Max(cellPopulation, 0));
                }

                //The modal already disables Confirm when the limit is exceeded, this is a safety net
                int harvestLimit = entityManager.GetHarvestLimits(SelectedEntityIndex);
                if ((harvestLimit > 0) && (totalToChange > harvestLimit))
                {
                    Debug.LogWarning($"{LogChannel} Cannot harvest {totalToChange} of Entity {SelectedEntityIndex}, exceeds the per-action limit of {harvestLimit}!");
                    OnModifyCancelled();
                    return;
                }

                int totalChanged = 0;
                for (int i = 0; i < _selectedCells.Count; i++)
                {
                    Cell cell = _selectedCells[i];
                    if (entityManager.TryHarvestEntityFromCell(cell.Column, cell.Row, SelectedEntityIndex, requestedAmounts[i], out int changed))
                    {
                        successCount += 1;
                    }

                    totalChanged += changed;
                }

                Debug.Log($"{LogChannel} Harvested {totalChanged} of Entity {SelectedEntityIndex}");
            }

            if (successCount > 0)
            {
                OnModifySuccess(ModifyMode.HARVEST);
            }
            else
            {
                OnModifyCancelled();
            }
        }
        #endregion

        #region Introduce
        private IEnumerator ShowIntroduceModal(int entityIndex)
        {
            _modifyCellModal?.ShowModal(ModifyMode.INTRODUCE, entityIndex, OnInputModified, OnIntroduceConfirmed, OnModifyCancelled);
            yield return new WaitForEndOfFrame();
            _modifyCellModal?.UpdateModal(entityIndex, _selectedCells);
        }

        protected void OnIntroduceConfirmed(ModifyCellModal.UnitMode unitMode, float amount)
        {
            _modifyCellModal?.HideModal();

            int successCount = 0;
            EntityManager entityManager = SandboxManager.Instance.EntityManager;
            if ((entityManager != null) && (_selectedCells.Count > 0))
            {
                //Introduce is always discrete, so every cell receives the same amount
                int requestedAmount = ModifyCellModal.GetRequestedAmount(ModifyCellModal.UnitMode.DISCRETE, amount, 0);
                int totalToChange = requestedAmount * _selectedCells.Count;

                //The modal already disables Confirm when the limit is exceeded, this is a safety net
                int introduceLimit = entityManager.GetIntroduceLimits(SelectedEntityIndex);
                if ((introduceLimit > 0) && (totalToChange > introduceLimit))
                {
                    Debug.LogWarning($"{LogChannel} Cannot introduce {totalToChange} of Entity {SelectedEntityIndex}, exceeds the per-action limit of {introduceLimit}!");
                    OnModifyCancelled();
                    return;
                }

                int totalChanged = 0;
                foreach (Cell cell in _selectedCells)
                {
                    if (entityManager.TryIntroduceEntityToCell(cell.Column, cell.Row, SelectedEntityIndex, requestedAmount, out int changed))
                    {
                        successCount += 1;
                    }

                    totalChanged += changed;
                }

                Debug.Log($"{LogChannel} Introduced {totalChanged} of Entity {SelectedEntityIndex}");
            }

            if (successCount > 0)
            {
                OnModifySuccess(ModifyMode.INTRODUCE);
            }
            else
            {
                OnModifyCancelled();
            }
        }
        #endregion
    }
}
