import { z } from "zod";

export const customerSchema = z
  .object({
    codcli: z.coerce.number(),
    nomcli: z.string(),
    dircli: z.string(),
    telcli: z.string(),

    codven: z.coerce.number(),
    codciu: z.coerce.number(),
    codtip: z.coerce.number(),
    codrut: z.coerce.number(),

    dianac: z.coerce.number(),
    mesnac: z.coerce.number(),

    noitbi: z.coerce.number(),
    nocheq: z.coerce.number(),
    cueinc: z.coerce.number(),
    codcon: z.coerce.number(),

    rnccli: z.string(),
    celcli: z.string(),
    faxcli: z.string(),

    tipncf: z.coerce.number(),
    nulo: z.coerce.number(),

    balcli: z.coerce.number(),
    fecing: z.string(),

    emacli: z.string(),

    limcre: z.coerce.number(),

    refcli: z.string(),
    repcli: z.string(),
    alecli: z.string(),

    monpag: z.coerce.number(),
    fecpag: z.string(),

    numpag: z.string(),

    codesec: z.coerce.number().nullable(),
  })
  .passthrough();