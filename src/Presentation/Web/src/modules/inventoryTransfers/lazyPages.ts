import { lazy } from "react";

export const TransfersPage = lazy(() => import("./TransfersPage"));
export const TransferPrintPage = lazy(() => import("./TransfersPage").then((module) => ({ default: module.TransferPrintPage })));
