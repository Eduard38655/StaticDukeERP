import type { RefObject } from "react";

export type EditBankFormData = {
  codban: number;
  desban: string;
  rncban: string | null;
  nulo: number;
};

export type NewAccountFormData = {
  codcue: number;
  numcue: string;
  codban: number;
  descue: string;
  dircue: string;
  telcue: string;
  gercue: string;
  ultche: number;
  balini: number;
  fecini: Date;
  forche: number;
  tipcue: number;
  nulo: number;
  cuecon: string;
  codtar: number | null;
  cuenta: number | null;
  orden: number | null;
  fornom: number | null;
  cuepri: string | null;
};

export interface DialogDeleteProps {
  id: number | null;
  title: string;
  dialogRef: RefObject<HTMLDialogElement | null>;
  onClose: () => void;
  onSaved?: () => void | Promise<void>;
}
